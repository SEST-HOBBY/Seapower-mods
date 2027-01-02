# R16 — Sea Power 0.9.3 Build 261123 public beta (ea653e49)

## 15-16 December 2026: Build 261204b, Keel 0.9.0 and Pop-Out Windows 2.1.0

Sea Power's 4 December beta (0.9.3-261204b, Seapower-Scripts `d407c91e`) and
the authors' updates since 2 December are taken in from the 15 December
capture. What MNO has reviewed is now data, not code: `data/game-builds.json`
(game builds), `data/dcm-images.json` (Dynamic Campaign Mod images) and
`data/author-images.json` (the other authors' DLLs SEST binds).
`tools/sync_game_builds.py` writes them into `GameBuilds.cs`, `DcmImages.cs`
and `AuthorImages.cs`; adding a reviewed image is one entry there plus the
tests. A game build not in the list no longer switches MNO off: every
feature starts behind its own checks and logs what it could not do
(`RequireReviewedBuild=1` in `plugins/sest_runtime.ini` restores the old stop).

Since 25 December 2026 a Dynamic Campaign Mod version not in the list no longer
switches the GCO features off either. `data/dcm-contracts.json` names, for each
feature, the DCM methods whose code it relies on; on an unlisted version the
feature runs when that code is the same as in one reviewed version
(`runtime/DcmFit.cs`, by the fingerprints of `runtime/DcmFingerprint.cs`), and
stands down alone, with the method named in the log, when it is not. The
members a feature binds are still checked by the feature. `DcmNewVersions=0`
restores the old stop. For a new DCM version:

1. `python3 tools/dcm_contracts.py <references> <DynamicCampaignMod.dll>` says
   which features run on it as MNO stands. Those need no MNO update.
2. To review it, run `tests/run-review-tests.sh` on it, add it to
   `data/dcm-images.json`, run the first command again with `--write`, then
   `tools/sync_game_builds.py`.
3. On the public beta the campaign map also needs an MNO Loader that names the
   new DLL: Keel lets a loader adapt only the hashes it claims.

When a feature starts to rely on the inside of another DCM method, add the
method to its `unchanged` list and run `--write` on every reviewed DLL.

Since MNO 1.2.22 the same holds for the other authors' mods of
`data/author-images.json` (Pop-Out Windows, Group Manager, Contact Log, Combat
Cost Tracker, Coordinated Strike Tool, CV-16, Identify Expanded, Topographic
Map; three more are only timed). `data/author-contracts.json` names, per mod
and SEST feature, every method of the author's the feature hooks, rewrites or
calls; on an unlisted image the feature runs when those have the same code as
in one reviewed image (`runtime/AuthorFit.cs`), and stands down alone
otherwise. SEST UI Follow-up and Identify Data Paths ask the Runtime
(`AuthorFit.FitsFile`). `AuthorNewVersions=0` restores the old stop. For a new
version of one of these mods:

1. `python3 tools/author_contracts.py <references> <the mod's DLL>` says which
   SEST features run on it as MNO stands.
2. To review it, run `tests/run-review-tests.sh` with it in the references, add
   it to `data/author-images.json`, run the first command with `--write` on
   every DLL of that mod at hand, then `tools/sync_game_builds.py`.

Backtest on the versions at hand (31 December 2026): Topographic Map 1.8.1 to
1.8.2 would have kept its feature; Pop-Out Windows 2.0.1 to 2.2.0 (three
releases) and Combat Cost Tracker 0.8.0 to the Expansion Pack's 0.8.2 changed
the methods MNO touches, so those would still have waited for a review.

Whole copies of other authors' unit files (`runtime/StaleCopies.cs`,
`StaleCopyRules.cs`): `tools/build_copy_manifest.py` records each copy in
`runtime/CopiesData.g.cs` (Workshop item, fingerprint of the author's file it
was made from, MNO's changes key by key). In the game, when the author's file
right below MNO's copy no longer has that fingerprint, `FileManager.GetFile`
answers with the author's file and MNO's changes are put on the data
`IniHandler.open` read from it. Run the tool after the packs are rebuilt or
mods-source is taken in, before the Runtime is built (`tools/tests/
test_copy_manifest.py` fails otherwise). Not covered: files with `#!`
directives and files that only share a name with a captured one (`--report`
lists them). `StaleCopies=0` turns it off. A change keyed by a numbered section
(`WeaponSystem9`) follows the number, as a key-level patch would, so an author
who renumbers a hull's systems still needs a rebuild.

- Keel 0.9.0 loads the SEST plugins through the MNO Loader compat pack
  (`integration/mno-loader`), one claim per adapted image; the player trusts
  the pack in game.
- Dynamic Campaign Mod 1.0.5 sets `CommanderBook.Fallback` itself, so
  `WorldCommanderBook` stands down when DCM has done it.
- Coordinated Strike F8 pop-out: Pop-Out Windows 2.1.0 copies a floating
  window to the desktop only when Noesis says it needs rendering, and the
  author's panel is drawn into a RenderTexture outside Noesis, so SEST calls
  `TextureSource.Invalidate()` after input and twice a second. Typing and keys
  reach the floating panel. Checked on the owner's PC.
- Contacts pop-out: Pop out and Return to game now move the window in two
  steps, a frame apart and outside Noesis input. Moving it inside the click
  crashed the game in Noesis `View.Update` with Pop-Out 2.1.0 on 261204b,
  because 2.1.0 gives a floating window its clicks from the window procedure.
  `ContactsPopOut=0` keeps Contacts on the main screen. Checked on the
  owner's PC (popped out and returned twice; Group Manager popped out and
  returned through Pop-Out's own menu).
- Contacts window order: with a game window opened after Contacts, Contact
  Log 1.0.1's `UpdateStacking` put its window back at the end of the game's
  window panel and the game put its own window back after it, four times a
  second (fps 65 to 50, the close button re-wired each time). A transpiler on
  `UpdateStacking` pauses only that move while it keeps being undone (more
  than two requests, each within a second of the last); Z-order stacking and
  click-to-front are unchanged. On the PC the swap stopped and fps went back
  to 65. HookTests checks the transpiler against the real Contact Log 1.0.1.
- Contacts bar button (16 Dec, game 0.9.3-261216): Contact Log 1.0.1 puts
  its Contacts button in Standing Orders' own grid cell and moves it left by
  its width ("layout is untouched"). Up to 261204b a star column left of
  Standing Orders (column 7) took it; on 261216 Contact Log logs Standing
  Orders in row 0 column 0, and the owner saw Contacts and Standing Orders on
  top of each other. `ContactBarSlot` leaves the old layout alone and
  otherwise gives the button a real slot: a new Auto column just left of
  Standing Orders in a Grid (children right of it move one column), or the
  slot before it in a StackPanel, WrapPanel or DockPanel; no shift. It logs
  the panel it found once ("Contacts bar button: ..."). `ContactsBarSlot=0`
  in `[Runtime]` keeps Contact Log's placement. HookTests checks Contact Log's
  methods and the column arithmetic; the layout itself needs the game.
- Global Command Operations: Sea Power reads a city's `Ports=` and
  `Airports=` as comma-separated lists, so a base named with a comma had its
  port in no city ("No city contains the port Port Ream Naval Base (Cambodia,
  PLA support)"). Ream and three bases of the legacy world campaign are
  renamed with " - ", the builder writes " - " for a comma and
  `check_dynamic_campaign.py` refuses one
  (`tools/tests/test_world_base_names.py`).
- Global Command Operations Career (16 December, owner's request): 59 starts
  in every theatre, 7 of them at air bases (`command_structure.py`).
  `WorldStartChart` keeps the base names on DCM's start chart from printing
  over each other (DCM frames all of a navy's starts on one chart and labels
  the 8 nearest bases with no overlap check). `WorldRestation` adds *Fly Out*
  under Fleet: a task force or air base commander takes over a group or
  field already in another start zone through DCM's own
  `Promotions.Relieve(..., demote: false)`, with the relief post replaced for
  that one call; the ships left behind keep their commander.
  `WorldRestationTests` runs both against DCM 1.0.5: all 59 charts, and the
  move on a Career state built with DCM's own `CommandTree.Sync`.
- Hidden aircraft in the mission editor (27 December, owner's request; not yet
  played). A unit with `HideIn=MissionEditor` is out of the editor's unit lists,
  but the menu that adds aircraft to an air base or a carrier
  (`FlightDeckEditorViewModel.AddableVehicles`) offered every aircraft the base
  can take, on 0.9.3-261116 the only way to add one; the beta's aircraft picker
  asks `HideIn`, its old menu does not. `EditorHangarList` takes the hidden ones
  out of the menu once the game has filled it. `VehiclesOnBoard`, from which a
  mission's air group is loaded and saved, stays whole, so a mission with a
  hidden aircraft aboard keeps it. `EditorHangarList=0` leaves the menu alone.
  `EditorHangarListTests` runs it on the classes of both versions.
- MNO's own Formation Manager layout (27 December, owner's request; not yet
  played). `ui/FormationBoard*.cs` put compact cards and tiles into the game's
  own Formation Manager window: type filters, Compact / Detail, Fold all, Form
  up, Detach, Rejoin, Lead, Free / Tight / Hold, EMCON, a see-through
  background (100, 75, 50, 25 %; text stays solid), and drag and drop to
  join, reorder, split and merge formations (merging two asks first). The
  title-bar button goes Enhanced UI, MNO UI, Stock UI; Enhanced stays the
  default while Group Manager is installed, and without it the window opens in
  MNO UI. Written from the window's behaviour and the game's own classes:
  Group Manager has no licence, so none of its code was opened or used. Its
  grouping of aircraft symbols on the map is not replaced. An error turns the
  layout off and gives the game's window back. `FormationBoardTests` covers
  the rules, the control texts and every game member the code names, on
  0.9.3-261116 and the beta; it does not draw the window.
- Friendly forces in GCO battles (26 December, owner's request, after a battle
  off Cyprus lost through Israeli boats and F-16s that took no orders from the
  player). In a Career, DCM marks every unit of the player's side outside his own command
  as an ally (`BattleSides.Mark`) and its battle AI fights them as a third
  side; their losses still count in the report. `WorldBattleCommand` takes the
  mark off again, so they are the player's in that battle, except forces on a
  planned task: convoys and their escorts, landings and their cover, planned
  strikes with the fighters sent along, support of a land front, harbour
  supply, replenishment, airlifts and moves to another base. Patrols, hunts,
  searches and air cover are not tasks here. An aircraft and the ship or
  field it flies from always change hands together, as DCM requires, so one
  free aircraft brings its field along. The YOURS / BESIDE YOU tags and the
  lines before the battle follow the same rule. The campaign's chain of command
  and DCM's scoring are untouched: a tasked force's losses still count for the
  side. DCM's own option "Command every ally yourself" gives tasked forces too
  and goes first. `WorldBattleCommand=0` in `[Runtime]` keeps DCM's rule.
  `WorldBattleCommandTests` runs DCM's own marking on DCM 1.0.4 to 1.0.7;
  given a GCO battle autosave as a fifth argument, it plans that battle and
  prints who commands what with and without the change. Not run in the game yet:
  `docs/playtests/battle-command-20261226.md`.

## 30 November 2026 development candidate

The reviewed external Anchor Chain reference is now 1.3.2, SHA-256
`5e5724b511d747fbaaf4002de6ce2a60562d86b80ba84ce52fe469daa8ce5e31`.
Metadata review preserves the bounded fork's public contract and its 1.1.0.0
identity. The upstream loader and its Keel bridge are not started. The new
`BetaApiTests.UpstreamAnchor.cs` regression checks the reference, public
surface and loader admission policy.

Detailed Rigging observations are opt-in and bounded. They distinguish managed
receiver references, count complete Unity frames, snapshot Harmony owners and
associate the largest wall intervals with the preceding observed method frame.
They do not change Rigging scheduling or claim a performance fix. The marker
and fixed-save comparison protocol are documented in
`docs/mno/steam-prep-20261130/CONTROLLED-COMPARISON.md`.

Topographic Map 1.8.1's exported notice is R.A.T.S. Source License 1.0. The
retained historical MIT notice applies to the earlier releases it covered;
current packages carry both notices with their scopes identified. This does
not resolve the owner's recorded permission hold. Earlier dated sections below
remain history and do not relicense current author releases.

This candidate starts from pushed source `0aefbad21`. The reported unpublished
commits `c8b7aea1e` and `b294909b7` remain unavailable and are not represented as
merged. Keep their checkout intact, reconcile them onto this development branch,
then rebuild before calling it the intended final MNO payload. Managed/fixture
checks do not replace PC acceptance or author permission evidence.

The 22:12 Brisbane PC playtest found both companion plugins still expected the runtime from before the GSCO rename. Rebuild them together with the runtime. The managed check and both package builders read the compiled `BuildPins.RuntimeSha256` field in each companion and compare it with the runtime bytes being shipped. These checks use the same `dnfile` dependency as the runtime API test.

22 November 2026, 11:29 Brisbane — Workshop compatibility

The R15 candidate read the 0.9.3 Build 261116 public beta. Topographic Map 1.8.0
and Pop-Out Windows 1.4.0 bundled the same Rigging 1.0.0 DLL. The loader orders
one verified copy first. Topography keeps its -50 m terrain correction and its
Workshop ID in the cache folder so Rigging can read the Mod Manager selection.
Pop-Out hooks were pinned to 1.4.0 (R16: 1.4.1, with Topographic Map 1.8.1 and Rigging 1.0.1). Identify Expanded 3.420.6967 uses the game's
native API. Its SEST settings and audio redirection remains enabled. The retired
flat-map DLL is absent from the current author item.

The R16 candidate was first built on the 24 November 23:53 Brisbane capture and re-pinned on the 28 November capture. Dynamic Campaign Mod now reports 1.0.4 (1.0.4+80b69d88), with SHA-256 `b816459dba7fb76b56460006aeabd4e5cce0fe930f8025a72b040af039d07c25` (1.0.2 was `18a2416e6dd51bd574a5012405b088442b4ef84f54028c73cd7b396429be9929`). The members SEST binds and the four image rewrites are unchanged; 1.0.4 wraps its log in its own `ModLog` and its AI closes to its own hold range less 25 nm instead of a fixed 100 nm, which the tests now follow. The campaign adapter, world operations, battle preparation, placed storms, local weather and campaign ice use this image. Group Manager 0.2.23 (`SeaPowerSquadPanel.dll` `b0ccafb3`) adds members only; SEST binds none of the changed ones. Eight held Alpine-family, Saronic, K5, EC-2, XQ-58 and MV-75 images were re-uploaded on 28 November and still reject 0.9.3 by their own guards, so their holds are re-keyed to the new hashes. The candidate includes nine new Workshop subscriptions in its PC load order.

**Enhanced Decoy 0.5.4** (`EnhancedDecoyMod.dll` `7cd4f160`) now runs on
261123 instead of rolling itself back. It was written for one chaff attacher
(`WeaponSystemChaff._chaff`) and one `_ammoInUse` field; 261123 has a list of
rounds, each with its own ammunition, attacher and band (with Realistic
Countermeasures on, a Both ammunition is split into `<name>~chaff` and
`<name>~flare` rounds). The adapter (`AssemblyAdapters.EnhancedDecoy.cs`,
audit `chaff-attacher-field=1, chaff-attacher-read=2, chaff-band-ammo=33,
cloud-launch-signature=1, countermeasure-gate-target=1,
effect-cartridges-signature=1, expiry-filter-off=1, flare-pass-through=3,
launch-band-target=1, locations=2, manual-band-signature=1,
own-launch-band=5, own-ready-band=4, radar-ignore-filter-off=1,
ready-band-target=1, salvo-result=1, threat-filter-target=1`) reads
ammunition and attacher from the same round (the first whose band covers
chaff, else round 0) and names the 261123 signatures in the author's
validator and hook list. CanLaunch, LauncherReady and ManualChaff move to the
band versions and leave Flare requests to the game; the mod's own launches
and readiness checks ask for Chaff, so a salvo never fires `~flare` rounds;
CanLaunch reports its salvo as a launch, so the order log shows chaff out.
ThreatFilter moves to `AutoRelease` and CountermeasureGate to
`CheckCountermeasureLockBody`, where the author's patterns match exactly.
AutoRelease's one threat-list read serves both release paths, so with
Realistic Countermeasures on an upgrade-ready air-decoy launcher no longer
releases flares on its own against infrared missiles. Two transpilers are
off because no 261123 method holds their pattern: ExpiryFilter (an air decoy
ends at launch time plus the native lifetime, not the modelled powered and
fall time: earlier for a long fall, later for a swarm decoy launched after
its modelled sea impact) and IgnoreFilter on
`ActiveRadarSeeker.searchForTarget` (the filter on
`createListOfPotentialContacts` stays). GameApi.Validate and Hooks.Validate,
including every transpiler check, pass in `R6_EnhancedDecoy`;
DecoyMapApi.Validate stops only at Globals' Unity-only constructor. With
Realistic Countermeasures on, 261123's automatic release launches through
`LaunchRound`, which no author hook sees; manual orders still go through the
mod.

**MV-22 Deck Operations 1.1.37** (`OspreyDeckOps.dll` `fcbe4762`, Workshop
3806466625) now installs its patches on 261123. Its entry point looks up
five patch targets and gives up when any is missing, which on the PC showed
as `[MV-22 Deck Operations] Patches disabled:
System.MissingMethodException: An MV-22 deck operations patch target was not
found.` Four of the five exist as written. The fifth is
`Utils.GetLoadouts` asked for by `(IniHandler)`; 261123 has only
`GetLoadouts(IniHandler ini, bool addDefault = false)`. The adapter
(`AssemblyAdapters.OspreyDeckOps.cs`, audit `loadouts-lookup=1`) widens that
one lookup to `(IniHandler, bool)` and changes nothing else: only
`Mod.TriggerEntryPoint` differs from the author's image, by five added
instructions and one changed constant. The author's postfix
`DeckLoadoutsReadyUp(IniHandler __0, Dictionary<string, Loadout> __result)`
binds the first argument and the result, so it fits unchanged; it writes the
MV-22 ready-up times into the dictionary `GetLoadouts` returns, which on
261123 is a new copy for each call and for either `addDefault` value. Every
other lookup in the image was checked against the 261123 game assembly and
resolves as written: `ClearRunway.GetTaxiPath` and
`FlightDeck.FindValidRoutes` (the Wasp recovery route repair),
`AlignAtElevator.IsFinished` and `stoppingEngines` (engine stop before the
elevator), and for the deck diagnostics `Spawn._startTime` (a double),
`FlightDeck.getObjectToLaunch`, `onEnter` and `_flightDeckTask` on the
eleven deck phases, `FlightDeck.OnUpdate` and `Spawn.onUpdate`.
`R6_OspreyDeckOps` runs the adapted entry point against the real game
assembly beside the adapted Osprey Mechanics 1.1.46 (`7761f0a9`,
`AssemblyAdapters.OspreyMechanics.cs`, audit `climb-pitch=1, hover-fuel=1`): it returns
without an exception, logs the author's `1.1.37 loaded` line and no
`disabled` line, and asks Harmony for exactly its 22 patched methods, each
hook parameter checked against its target. The test records those requests
instead of installing them, because compiling the game methods outside the
Unity player fails in `Globals`' constructor; the detours themselves and the
behaviour on deck are for the PC test. PC check: `LogOutput.log` has
`ADAPTED OspreyDeckOps in private cache: loadouts-lookup=1; original
Workshop DLL and asset paths preserved.`, and `Player.log` has
`[MV-22 Deck Operations] 1.1.37 loaded; shared cached identity lookup; deck
routing and native armed loadouts preserved.` with no
`[MV-22 Deck Operations] Patches disabled:` and no `Deck diagnostics
disabled` or `Engine-stop diagnostics disabled` line.

Osprey Mechanics 1.1.46 itself (`7761f0a9`) loaded on 261123 through its
hover-fuel adapter but then switched itself off in game: `BepInEx.log` had
`MissingMethodException: FixedWingFlightPhysics.GetMaxClimbPitch(float,bool)`
from `HoverFlight.Install`, and the author's catch in `TriggerEntryPoint`
calls `UnpatchSelf`. 261123 has only `GetMaxClimbPitch(float speedTradeSecs,
[opt] bool applyClimbRateCap = true, [opt] float throttle = 1, [opt] float
tradeTo = -1)`. The adapter (audit now `climb-pitch=1, hover-fuel=1`) widens
that one `Type[]` to `(float, bool, float, float)`: ten added instructions
and one changed constant in `HoverFlight.Install`. The author's prefix
`CruiseClimbLimit` and postfix `CruiseClimbComputed` bind `__instance`,
`speedTradeSecs`, `applyClimbRateCap` and `__result` by name, which 261123
keeps, so they fit unchanged; the prefix caps the speed-trade time at 30 s
when the game asks with the climb-rate cap on, which on 261123 is
`GetDesiredPitch`'s out-of-combat cruise climb (180 s, cap on; not while
`IsRouteClimbing`, where the game uses `GetRouteClimbPitch`). Every other
lookup in the image was run or checked against the 261123 game assembly and
resolves as written. `R6_OspreyMechanics` now runs the adapted
`TriggerEntryPoint`: no exception, no error line, the author's `V-22 rig
1.1.46 ready` line, and exactly 30 patch requests on 25 game methods with
all 48 hook parameters bound. One name the image reads at run time is gone:
`FixedWingFlightPhysics._dragPower`, used only for the `drag=` value in the
author's `V-22 cruise climb` trace line, which prints empty. PC check:
`LogOutput.log` has `ADAPTED OspreyMechanics in private cache: climb-pitch=1,
hover-fuel=1; original Workshop DLL and asset paths preserved.` and
`[Info   :OspreyMechanics] V-22 rig 1.1.46 ready; ...`, with no
`[Error  :OspreyMechanics]` line.

## Original R15 reference build

Runtime 1.8.0 / UI 1.6.0 / bootstrap 0.7.0, revision
`R15-20261117-sea-power-093-aae79728`, for the 0.9.3 Build 261116 public beta
(`Seapower-Scripts.dll` `aae79728…7a74`) only. Built with `build-roslyn.ps1`
against `SEST-Beta-References-20261117-181824-e799d6`; `verify.py` passes all
16 managed and installer checks and the upgrade from the released R14, in
which the game and Group Manager change underneath the installed files. It
has not run in the game.

The 0.9.3 public release is a different file from the public beta (the beta
carries toss bombing) and has not been captured. R15 stays off on it, as R14
stays off on every 0.9.3 file.

**Pins.** Two of the fifteen captured references moved: the game and Group
Manager (`SeaPowerSquadPanel.dll` 0.2.22, `eff3fa12…`). The enable flag is
`enable-093-261123-ea653e49` and the private cache folder
`beta-api-r16-261123`.

**21 November capture.** Two author files moved and are re-pinned.
R.A.T.S. Pop-Out Windows 1.3.0 (`cdc191fd…`) is the only Pop-Out image SEST
accepts; 1.1.3 and 1.2.3 are no longer accepted, so on them every Pop-Out
integration stays off ("pop-out bridge inactive for an uninspected Pop-Out
DLL"). 1.3.0 moved the tracked window list and the see-through list to
`ScreenCutOut` (`Windows`, `Collect`), `FindButtonsPanel` to
`SmartWindows.TitleBar` and `Flatten` to `ScreenResources`; the Contacts,
Group Manager, F8 strike and camera-compass bridges follow them. Its
`TitleMenu.Set` now skips windows whose view model comes from another mod, so
a prefix on `TitleMenu.Ours` keeps the "popout" entry on SEST's F11 window.
The Topographic Map 1.7.0 (`32b00107`) still draws its shallow-water line at
-48 m against the game's -50 m and keeps the same one-constant adapter
(`Topography170`); only its `HeightReader` constructor shape changed. Its
flat-map file (`227ec990`) is still held, with the same 11 missing members.

**Game.** Nothing SEST binds was removed or renamed in 0.9.3. Of the game
methods SEST hooks or the adapters assert a shape on, four bodies changed:
`PauseMenuViewModel.InitialiseMissionPause` (it now reads
`LinearCampaign.PlayedMissionIfRunning`; the Exit button SEST's postfix
relabels in a world battle is built as before),
`WeaponBase.setCourseTowardsPosition` and `WeaponSystemLauncher.OnUpdate`
(the Missile Control and Optimal Target adapters' counts still hold, and the
authors' own validators pass), and `AI.MaintainMPA` (hooked only by the held
EC-2 jamming plugin). Task Force points are now booked in one account
(`LinearCampaignTaskForcePointsAccount`); SEST reads no Task Force points.

**Group Manager 0.2.22.** The author's file no longer calls
`MapFormationViewModel.get_MembershipDisplay`, so the loader's 0.2.17 rewrite
and its bridge call are retired and the plugin loads from its Workshop file.
Every member SEST binds exists with the same signature; of the methods SEST
hooks only `Plugin.LateUpdate` (a disposed guard) and
`SquadBarController.UseState` (a backdrop call) changed, and SEST's patches
on them are a postfix and a prefix. Formation UI mode, the layout correction
and the pop-out bridge are re-pinned to `eff3fa12…`. The provenance test
uses Identify Expanded for the cached-image case.

**Holds.** Seventeen images are held before CLR load. By the member check:
Enhanced Decoy, Multi-Stage Missiles, Osprey Mechanics (with Osprey Deck
Ops), the flat Topographic Map and, new, the Custom Loadout Editor's
`LoadoutManager0_8_7.dll` (`FileManager.FileExists(string)`). By profile:
ExtendedGuidance. By the author's own build check, run against the 0.9.3
file: Saronic Corsair USV and K5 Kraken (unchanged files), and the six
Alpine-family images re-uploaded on 16 November under their new hashes
(Alpine Sea Power, MV-75 fixture tilt, EC-2 jamming, Exterior Cameras,
XQ-58 Shadow, MV-75 Crew Escape). Adapted as before: Dynamic Campaign Mod,
Identify, Coordinated Strike, Test Range, Optimal Target, Missile Control
and the Topographic Map.

**Not re-pinned.** The CV16 helicopter flight-flag correction
(`ui/PerformanceReview.cs`) still pins the Liaoning's old `CV16.dll`
(`c592e4c1…`). The author's 17 November file (`6f3dc211…`) catches the
failing read itself, so the correction reports itself inactive and nothing
is lost. The stutter-diagnostic pins for Enhanced UI and UI Worker Probe are
older than their files, as in R14 (timing hooks only); the Topographic Map's
is moved to 1.7.0.

**Not yet run under SEST's loader:** the Custom Loadout Editor's selector
and beta variant, Kinematic Range Uncap, and the Liaoning's `CV16.dll` and
`J15Systems.dll`. All four are admitted unchanged by the member check.

# R14 — Sea Power 0.9.2 Build 261113, 14 November 2026

Runtime 1.7.0 / UI 1.5.0 / bootstrap 0.6.0, revision
`R14-20261114-sea-power-092-3f56861f`, for the public release 0.9.2 Build
261113 (`Seapower-Scripts.dll` `3f56861f…503a`) only. Built with
`build-roslyn.ps1` against `SEST-Beta-References-20261115-121546-19bf27`, whose
files match its own manifest; `verify.py` passes all 16 managed and
installer checks and the upgrade from the first R14 build. The first build of this revision passed step 1b on the PC on
15 November; this rebuild, with the three game-hash holds and the save-only
Costs tab, has not run in the game yet.

**Pins.** Seven of the fifteen captured references moved: the game, Noesis
(`c5f13e31…`), Anchor Chain 1.2.0 (`17abaf4b…`), Pop-Out Windows 1.2.3
(`6f3668aa…`) and the three Unity modules. On 15 November Steam briefly
shipped an Anchor Chain (`071df2d9…`) that hands over to a second loader,
`AnchorChain.Runtime.dll` 0.5.5 (R.A.T.S. Keel); its author rolled it back the
same day, so the pin is the original 1.2.0 again. Neither file would have run
on 0.9.2, and SEST's loader admits neither as a plugin. On 28 November the author
shipped Anchor Chain 1.3.0 (`c92dd936…`), and the pin follows it. Its public
members are the same as 1.2.0's; the one change is a private `KeelBridge` class
that offers, on the main menu, to switch the installation to R.A.T.S. Keel.
SEST's loader never loads the upstream image, so the offer does not appear
through SEST; a player who accepts it elsewhere hands the mod list to Keel,
which stops SEST's loader. On 30 November it shipped Anchor Chain 1.3.2
(`5e5724b5…`), and the pin follows it again: the public members are the same
as 1.3.0's and only the private `KeelBridge` offer changed (a check box removed,
the opt-out moved once the offer is drawn). Anchor Chain's preloader, Identify,
Contact Log, Squad Panel, Combat Costs, Harmony, BepInEx and Cecil are
unchanged. SEST's Anchor Chain fork exports every public member of Anchor
Chain 1.2.0, so plugins built against 1.2.0 bind to it. The enable flag is
`enable-092-261113-3f56861f`.

**Loader.** `BetaAssemblyPolicy.Prepare` now checks every author image against
the members the game really has, after any rewrite and before the CLR sees it
(`UnresolvedNativeMembers`: types, fields, methods, signatures, locals and
catch types). Mono fails a whole method when it compiles a missing member, so
such an image is held with the member named instead of half-running. A plugin
whose library beside it would be held is held too (`HeldDependency`). On the
capture this holds Enhanced Decoy and Multi-Stage Missiles
(`WeaponSystemChaff._ammoInUse`, gone in 0.9.2), Osprey Mechanics
(`Aircraft.UpdateFuelConsumption(float)`) with Osprey Deck Ops, and the flat
Topographic Map. The adapters, holds and bridges pinned to author files that
no longer exist are retired with their tests: Automatic SAR, Better TacMap,
the older Missile Control adapter, Osprey, Parallel Range Probe, the 1.5/1.6.0
Topography recipes, the old Test Range and Optimal Target images, and the
inline Decoy, Sub Ammunition, Second Thrust and R5 rewrites. Two fixes are
re-pinned to the current author files, which still need them: Missile Control
0.1.18.1 (`de8ba98e`; without the steering-g-load rewrite its own
`ValidateGame` throws on 0.9.2 and the plugin switches itself off) and the
Topographic Map 1.6.2 (`4490a285`; its metre-domain shallow-water line is
still -48 m against the game's -50 m). Still adapted as before: Dynamic
Campaign Mod (same audit), Identify, Coordinated Strike, Squad Panel, and the
current Test Range and Optimal Target images, whose native shapes 0.9.2 keeps.
Every parameterless author `Validate*` method of the admitted images was run
against the captured game: all return normally.

**Author build guards.** Sixteen Alpine-family DLLs carry the author's own
build check. Run against 0.9.2, six reject it (`HookChanged`): Saronic Corsair
USV and K5 Kraken (`ObjectsManager.removeObject`), Alpine Sea Power
(`CheckFiringConstraints`), the MV-75 fixture tilt (`FollowCamera.lateUpdate`)
and EC-2 jamming (`AI.MaintainMPA`). The startup holds are re-keyed to those
files; `BetaApiTests` runs every guard against the captured game and requires
SEST's decision to match the author's verdict. Three more images guard with a
fixed list of accepted `Seapower-Scripts.dll` SHA-256 values instead: Exterior
Cameras (one image in two items), XQ-58 Shadow and MV-75 Crew Escape. None of
the lists has 0.9.2's `3f56861f`, so they are held too; `BetaApiTests` reads
each list from the image and requires the same match.

**Mission ribbons.** 0.9.2's `ApplyMissionRibbonAwards(ini, int, string)` reads
the commander's nation and rank and returns `ApplyMissionRibbonAwardsCore`'s
rows unchanged, so the postfix still follows the native grant and its
persistent set. The core now skips a ribbon the commander holds, or holds a
replacement of (`ReplacesRibbon`); the runtime does the same. 0.9.2 refuses
to launch a won campaign mission again (`LaunchMission`,
`TryPrepareTaskForceForMissionLaunch`), so a mission's runtime ribbons are
judged once per campaign. The game's new
`[RibbonAward_]` rules read campaign variables set by mission triggers, and no
trigger sees survivors rescued or a mission without a launch, so Red Line's two
runtime ribbons stay in the runtime.

`build-roslyn.ps1`, `build.py` and `verify.py` fall back to the preserved
Runtime 1.5.0 when the capture has no Workshop runtime file, instead of
stopping on the missing file.

# R13 — runtime mission ribbons and Admiralty filing, 10 November 2026

Runtime 1.6.5 / UI 1.4.15, revision `R13-20261110-mission-awards-499675cd`,
for the same beta 0.8.7-261107 (`499675cd…`) and Dynamic Campaign Mod
0.25.0.1 (`eacdb9a4…`) as R12 Final. On any other game build nothing binds:
the native image gate in `RuntimeFixesMod` is unchanged. The loader sources
are unchanged (AnchorChain `8692ecf9…`, Bootstrap `268462fa…`). Identify
changes only because it embeds the new runtime hash; the UI also bumps to
1.4.15 and logs the new pairing (`full Runtime 1.6.5 paired`). All game,
author and reference pins are unchanged.

## Mission ribbons granted at the debrief (`runtime/MissionAwards.cs`)

A campaign can name extra mission ribbons in a key the game ignores:

    [Mission<N>]
    SestRuntimeRibbonAwards=<spec>[|<spec>...]
    <spec>  = <ribbonId>[,<NationKey>...]?<term>[&<term>...]
    <term>  = objective:<ObjectiveId>=completed|failed|cancelled|notfailed
            | result>=<Result name>       e.g. result>=CostlyVictory
            | nolaunch
            | rescued>=<1-999>

Example: `sest_x?objective:Passage=completed&objective:Unseen=completed&nolaunch`.
Keys and values ignore case. Spaces are ignored around `|`, `?`, `&`, `=`,
the `:` of `objective:` and `>=`. The parser takes `>=` as one token, but in
campaign.ini the game's `IniHandler` trims the spaces on both sides of every
`=` before the runtime reads the value, so `> =` reaches the runtime as `>=`.
`;`, `#` and `//` must not appear: the game's `IniHandler` cuts a value at
them (the design draft's `;` separator would have reduced every spec to a
bare ID), so `?` separates the ribbon from its conditions. The key is read
as the native `TaskForceModeRibbonAwards` is: `[Mission<N>]` first, then the
mission event's own section, in every campaign rule source (the campaign
file and its `File`/`Base` definition).

- The part before `?` goes through the native `TryParseMissionRibbonAwardSpec`
  and `AllowsCommanderNation`, so nation selectors test the committed
  `TaskForceCommanderNation` exactly as native awards do; no selector means
  any commander.
- `objective:` uses the native debrief precedence (cancelled, failed,
  completed, fail at end, complete at end) over the mission's objectives; an
  ID the mission does not have is false. `result>=` compares the native
  `Result` value (Incomplete 0 to DecisiveVictory 17). `rescued>=` uses the
  debrief's `PlayerSurvivorsRescued`, clamped at 0 as natively.
- `nolaunch` (the owner's RL05 rule): no weapon launched and no gun round
  fired by any unit of the player's task force (failed launches count), read
  from the live `Globals._playerTaskforce._weaponReport`, which the snapshot
  writes to the campaign only after the awards. That includes AI-controlled
  escorts and allied units in the player's task force: one that engages on
  its own makes the term false even if the player's own boat fired nothing.
  Noisemakers, chaff, MOSS decoys, sonobuoys, paratroopers, fuel tanks and
  CIWS rounds (`ProjectileFired − CiwsRoundsFired`) do not count. A missing
  report or an inconsistent count makes it false.

A prefix and a void finalizer on `SaveDebriefSnapshot` hold the mission
and debrief and then release them (being void, the finalizer lets HarmonyX
rethrow a native fault with its original stack); a postfix on the 3-argument
`ApplyMissionRibbonAwards` runs after the native completion gate and the
native awards. Each qualifying ribbon becomes one more native row
(`ReadRibbonDefinition`, `ToAwardRow(1, N, rank, "")`), merged in the native
order (Precedence, then DisplayName) and added to the commander's distinct
`TaskForceCommanderRibbons` set. The native writers then put it in the
debrief rows, the Task Force Service Record and the save as they do a native
award. Rows are rewritten for each completion and the set is distinct, so a
replay or reload never holds a ribbon twice; a ribbon the native rules
already granted is not added. Several specs may name one ribbon: the first
that qualifies grants it. The definition is the campaign's `[Ribbon_<id>]`;
runtime-only IDs are not listed in `[TaskForceRibbons] RibbonIds`. Red
Line emits the key (RL05 Silent Passage in `[Mission15]`, RLC1 Personnel
Recovery in `[Mission11]`) with both definitions in its
`commander_settings.ini`. Its `campaign.ini` names itself as its `[File]
Base`, so the key is read twice and each debrief logs two lines per runtime
ribbon: the verdict, then "already awarded" or the same "not met" line.

The log has one line per evaluated spec (`debrief mission N: runtime ribbon
<id> AWARDED | not met: <term> (<actual>) | ...` with result, objectives,
launched, rounds, rescued and nation). A key with any invalid spec grants
nothing for that mission (one line). A binding or evaluation fault disables
the feature for the session with one line; native awards are always kept.
`MissionAwards=0` in `[Runtime]` of `plugins/sest_runtime.ini` turns it
off; it is on when the line is absent, so the shipped file is unchanged.

## Blue or Red on GCO's start page (`runtime/WorldSideChoice.cs`)

Dynamic Campaign Mod 1.0.4 has no side choice: `StartScreenViewModel`'s
constructor takes `CampaignDefinition.PlayerSide(null)` (the first playable
side) and writes its id to `StartOptions.PlayerSideId`, which Theatre Commander
starts with. For Global Command Operations and its regional cuts only (the
ids in `runtime/GcoCampaigns.cs`), a prefix on
`StartScreen.Show` marks the page as being built, and a prefix on
`PlayerSide` answers that one null request with the side chosen on the page,
through the method's own argument, so DCM still looks the side up and checks
that it is playable. A postfix inserts a COMMAND: BLUE / RED row after the
flags in `CampaignScroll`. A click puts the campaign menu back as the current
window (so the page's Back still returns to it) and calls DCM's own
`StartScreen.Show` again. Career is unchanged: its navy comes from DCM's next
page. Nothing is written to files, saves or DCM state. The DCM image is
hash-locked (b816459d); `BetaApiTests.WorldSideChoice.cs` pins every member.
`WorldSideChoice=0` under `[Runtime]` leaves the page as DCM draws it. Lines:
"GCO side choice installed: ..." once per launch; "GCO side choice: start page
rebuilt for red|blue" per click; "GCO side choice unavailable; Dynamic Campaign
Mod's own start page retained: ..." once on any failure, after which DCM's
page is used.

## Destroyed bases, in every mission

`runtime/BaseAlerts.cs` (words and saved form in `BaseAlertRules.cs`) tells the
player when an air base, port, installation, bridge or oil rig is destroyed, and
when an air base stands but its runway is out. The game shows no line for either.
It is told in the mission's alert line with a link to the base, listed in the
closing report, kept in a save (`SESTBasesHit` in each side's section) and in a
Task Force campaign's debrief (the same key in the mission's debrief section; the
game ignores it without MNO). Launchers, radars, guns and vehicles are not told.
`BaseAlerts=0` leaves it out. `tests/BaseAlertTests.cs` checks it in the game's
own classes on both game versions; the line on the screen is not covered.

## The player's own Red and Blue (`runtime/WorldSidesRules.cs`)

Under the COMMAND row, "Choose nations" lists GCO's 43 nations; each is Blue,
Red or neutral. "Use these sides" reads GCO's `campaign.json` afresh, turns it
into the campaign of that line-up in memory (`WorldSidesRules.Apply`), gives it
to DCM's own `CampaignDefinition.FromText` (its reader and all its load checks)
and calls `StartScreen.Show` with the result. No file is written. DCM 1.0.7 and
later only, the start window with steps.

- The campaign id is `sest.world_sandbox_2028.sides.` and 15 characters for the
  line-up, so DCM keeps the saves of each line-up in a folder of their own.
  Line-ups that have saves are offered again as "Your saves: ...". The order of
  nations in the code (`Order`) may only be added to at its end. GCO's own
  sides are GCO itself, with its old id and saves.
- `runtime/WorldSavedGames.cs`: Continue and Load on the first page have the
  saves of all line-ups, newest first, and a save of other sides than the
  page's says which it has. It is loaded with the campaign of its own id, made
  as above. Before, GCO's page said "No save of this campaign yet." to a player
  whose career has other sides. View and loading only: no save is moved or
  written, and the save window inside a campaign is DCM's own.
  `WorldAllSaves=0` under `[Runtime]` leaves the page as DCM fills it.
- Neutral means out of the war: no bases, forces, buy list or Career start,
  only a name on the map. DCM knows two sides and treats every side but the
  player's as the enemy, so a neutral cannot be a third DCM side.
- A base on the soil of a nation on the other side is closed (`Hosts`: Yokosuka,
  Kadena, Rota and ten more) and its forces go to their nation's nearest base.
  The land war follows the nations too (`Land`): countries, corps, formations,
  reserves and ports take the side of their nation, a neutral's are left out,
  and a front is fought from the first day where both sides hold land in it.
  Finland goes with Norway, the Baltic states with Poland, Belarus with Russia
  (`integration/land-warfare/theatres.json`, "follows"). First
  orders keep their place and time and lose GCO's story once a major nation has
  moved. The seas are shared out again among each side's fleets.
- The land grid is baked with GCO's own sides, and DCM reads each cell's side
  from it. `runtime/WorldLand.cs` gives the cells the sides of the line-up after
  `LandMap.For`, and cuts a neutral's cells off from their neighbours.
  `WorldLand=0` under `[Runtime]` leaves the grid as baked.
- A line-up needs a main naval base and a Career start on each side; the panel
  says which is missing.
- Dynamic Campaign Mod logs "Story war_breaks_out: no paper for side ..." when a GCO war
  starts, with GCO's own sides too: GCO names no newspaper, and DCM's four are 1972
  and 1985 papers whose stories name Soviet forces. No page is printed.
- `WorldNationSides=0` under `[Runtime]` leaves the list out; it is on when the
  line is absent, so the shipped file is unchanged.

`runtime/WorldLand.cs` also remembers where in DCM's list each sea lane segment
is (`Lanes.StateOf`, which walks the list every time and took about half of the
campaign's time in samples). Same answers, checked at each use; `SeaLaneMemo=0`
leaves it out. `tests/WorldLandTests.cs` covers both.

`runtime/WorldTutorial.cs` adds the row "Tutorial" to GCO's first page: 14
lessons at Souda Bay on DCM 1.0.7's own lesson engine, then the whole war.

- Every text, the steps and the few forces they use are data:
  `integration/world-sandbox/sest-tutorial.json`. Edit it there; `build_regions.py`
  checks it against the campaign and the unit files (`world_tutorial.py`) and puts
  the copy beside `campaign.json`, which is not changed.
- The row lays that data over GCO's campaign in memory and gives it the id
  `sest.world_sandbox_2028.tutorial`, so its saved games lie in a folder of their
  own and no career is touched. GCO's land grid fits it (same bases and nations).
  `GcoCampaigns.IsWorld` covers it, so GCO's other features run in it.
- DCM opens only the orders a step names, holds the enemy until "Free play" and
  skips what a lost unit can no longer do. Four marks are MNO's: the weather
  window, the Arctic on the map, a tab of World Operations (F11), and any lane
  for Cover a lane. A strike lesson also waits for missiles still in flight.
- DCM 1.0.4 to 1.0.6 have no first page: no row, and nothing else changes.
- `WorldTutorial=0` under `[Runtime]` leaves the row out.
- `tests/WorldTutorialTests.cs` plays all lessons on DCM itself, without MNO's
  marks and with every unit lost too; `tools/tests/test_gco_tutorial.py` checks
  names, loadouts and hulls, and that no sentence of DCM's own tutorial is in it.

`runtime/WorldLift.cs` lets GCO's airlift fly. DCM gives a depot transports only
when an air base names it as its "port"; GCO's air stations are bases of their
own, so 51 of its 53 depots had none. Such a depot's transports now stand at
the nearest airfield of its side (its own nation's within 750 nm, an ally's
within 350 nm) and load from that field and the depot. A campaign begun earlier
gets them once, at its next load. Transports the player buys join the airlift
of the nearest depot, where DCM removed them. The computer's landings use ship
classes GCO's navies have in service. The troops each amphibious class carries
and each nation's transport aircraft are campaign data
(`integration/world-sandbox/landings_airlift.py`). A Career's commander of one
task force may ask for landing ships too, which DCM keeps for a task group and
up: the dock landing ships at once, the larger ones one and two promotions
later. `WorldLift=0` leaves DCM's own rules. `tests/WorldLiftTests.cs` runs it
on DCM itself, from the airlift order to the delivery and from a captain's
request at Souda Bay to his landing at Tobruk.

`runtime/WorldAirlifters.cs` and `WorldSealift.cs` give that airlift, and the
divisions at sea, the aircraft and ships that would carry them. A depot's
transports come in pairs of the types on its nation's list (`AirliftTypes.cs`):
C-17As for the eight air forces that fly them and for NATO's shared wing, Y-20s,
Il-76s, A400Ms and C-130s, and beside them civil aircraft such as Atlas Air's
and Cargolux's 747-8F. Each carries its own load (C-17A 58 t, 747-8F 100 t; DCM
has 15 t for all), and a flight still goes for 7.5 t, where DCM would wait for
half a load. A campaign begun earlier keeps its number of transports and gets
the types once, at its next load; the squadrons fly their own nation's flag. The
plain C-17A is MNO's alias of FAMM and MACE Loadouts' missile carrier
(`world-sandbox/own_airlifters.py`). Divisions sail in roll-on ships, vehicle
carriers and ferries, not in bulk carriers and tankers. The lists, loads and
their sources are in `world-sandbox/landings_airlift.py`. `WorldTransports=0`
leaves DCM's one type per nation. `tests/WorldAirliftersTests.cs` runs it on DCM
itself.

`runtime/LoadOrderOffer.cs` puts "MNO recommended order" in the Mod Manager's
Mod Profiles, always with the list of the installed MNO (`LOAD-ORDER.txt`).
The line shows the version, for example "MNO recommended order (1.2.14)". A
saved profile that ticks MNO and does not name mods that joined since is shown
as "MNO 1.2 (outdated: switches off 12 mods)", because the game's Load unticks
every mod a profile does not name. Only the shown text differs: Load, Save and
Delete get the profile's real name back, and nothing in `usersettings.ini` is
renamed or removed. Save under MNO's own name is kept as "My MNO order", since
the next Load writes MNO's entry fresh. A mod the profile names unticked, or
one that is not downloaded, does not count. `LoadOrderOffer=0` leaves the list
to the game. `tests/LoadOrderOfferTests.cs` covers it.

`runtime/Straits.cs` opens the Turkish straits and the shipping canals in the
game's terrain heights as it loads them, for the maps and for battle.
`runtime/StraitsRoutes.cs` keeps DCM's ship routes on that water, and
`runtime/CanalRoutes.cs` takes them over the edge of GCO's map in the Pacific and
round a canal that a ship is too big for or that an enemy holds. The points
come from `integration/straits` (`StraitsData.g.cs`). In a battle the canals are
also added to the game's own terrain edits, a kilometre wide, because a battle's
ground closes a narrower one (its own cut at Suez too);
`integration/straits/check_battle.py` measures the room for ships. `TurkishStraits=0`,
`ShippingCanals=0` and `CanalLimits=0` leave each out. `tests/StraitsTests.cs`,
`tests/StraitsRoutesTests.cs` and `tests/CanalRoutesTests.cs` cover them.

`runtime/CanalWaypoints.cs` sets the turns through them in a battle (27 December,
owner's request). A ship or submarine the player orders across land gets the
turning points of the canal or strait that leads there as ordinary waypoints
before the ordered one, and its formation follows the leader's track in single
file, half a mile apart, until the last ship is out. The rules are in
`runtime/CanalWaypointsRules.cs`; the turning points are found, and three hulls
steered through them on the ground a battle has, by
`integration/straits/pilot_turns.py`. An order that needs no passage, computer
ships and a mission's own waypoints are left alone. `CanalWaypoints=0` leaves it
out. `tests/CanalWaypointsTests.cs` covers it.

`runtime/WorldPlaces.cs` draws the canals, and the mission editor's bases, places
and MNO's names of the seas, on the game's other maps (27 December, owner's
request): the Task Force, Instant Action and briefing maps, the editor's, GCO's
and the battle's. What each gets, the marks and the zoom of each name are in
`runtime/WorldPlacesRules.cs`; the places are the lists of
`integration/editor-places`, the seas `WorldSeas.g.cs` from the same folder. It
patches nothing and nothing it draws can be clicked. `WorldPlaces=canals` draws
the canals only, `WorldPlaces=0` nothing. `tests/WorldPlacesTests.cs` covers it.

`runtime/WorldSites.cs` works with the Construction Extension for Dynamic
Campaign Mod (Workshop 3849094699) when it is installed: the land war's
countries get its real plants and dams too, and a site far from every base does
not change hands on the first day (`integration/land-warfare/README.md`).
The add-on's first look at the enemy's sites no longer sends a message for each.
`WorldSites=0` leaves it out. `tests/WorldSitesTests.cs` covers it with
stand-ins, because the add-on's own files may not be copied.

`runtime/WorldUnitLists.cs` sorts GCO's unit lists and fills in missing years
(27 December, owner's request). On the start pages Ships, Submarine and
Aircraft a click on CLASS, YEAR, EMPTY or the price sorts by it, a second
click turns it round; Dynamic Campaign Mod lists by price and its headings
are plain text there. The Shipyard already sorts by its other columns and
gets YEAR beside CLASS. Type groups stay, what you may order stays first and
a unit without a year is last. DCM takes the year from the author's
`ServiceDate`, which 376 of GCO's 1,804 units lack: 364 get one from
`integration/world-sandbox/service-dates.tsv`, where each row names its
source and what the year is, and 12 stay blank with the reason. An author's
own date always counts, and `tools/tests/test_unit_dates.py` names a new
unit that has neither. The Shipyard shows the year after aircraft names too.
View only. Each part switches itself off on a fault; `WorldUnitLists=0`
leaves all of it out. `tests/WorldUnitListsTests.cs` sorts DCM's own lists.
Entries another mod adds to the Shipyard (Expanded Ground Forces' divisions, each
standing on a cargo ship) get no year and stand last (`WorldShipyard.Own`).

`runtime/WorldHullPrices.cs` gives GCO's ships fairer prices (27 December,
owner's request: "Many modern hulls cost only 1 point without weapons").
Dynamic Campaign Mod asks a ship's campaign value less her standard weapons for
the bare hull. The value follows displacement, the weapons the game's prices,
so a modern hull is left at 1 point. Here a hull costs at least a quarter of
the standard weapons of the ship's usual fit, one figure for every fit, and at
most three times her campaign value; a dearer price of DCM's own stands. A ship
that stood at 1 point costs a quarter more with her weapons, and a Career's
ship starts get a quarter more points (3,500 becomes 4,375), so they buy as
many. New orders and new Careers only: ships in service or in refit, orders
already placed, points in hand, what a ship taken out of service pays, losses
and score stay, and the AI does not buy with points. The prices come from each
ship's own weapons in the game; `integration/world-sandbox/hull_prices.py`
shows what they make of ships read on the screen, and why a quarter. Dynamic
Campaign Mod 1.0.7 and later. A fault or `WorldHullPrices=0` leaves DCM's
prices and points together. `tests/WorldHullPricesTests.cs` compares DCM's own
price code before and after.

`runtime/WorldFixedFleet.cs` with `runtime/FleetLedgerRules.cs` is GCO's fixed
fleet, a FLEET choice on the start page that is off unless taken and kept in
the save (member `SestFleet`). The ledger is plain rules with no game or DCM
type in it and a versioned saved form (`mno-fleet-ledger/1`): the ships each
side began with and lost by class, what may be built during a war, the reserve
(start less lost less afloat), a draw that gives a group the ships there are
and a like ship for one that is gone, and Hold and Release for ships kept back.
The adapter binds it to Dynamic Campaign Mod 1.0.7: Shipyards.Order and
Admiralty.Ask refuse a ship of 1,000 t or more (`FixedFleetSmallCraftTons`),
AlliedWar.DeliverShips brings no ships, HullNames.Sunk strikes an enemy ship
off, and Cast.Make and HiddenSubs.Make, where DCM's game master makes the
enemy's new groups out of nothing, get their ships from the reserve: the class
asked while one is left, else the nearest in value of the same navy and kind
(submarine, carrier, surface), and no group at under half its ships. DCM's
pace, its cap on ships at sea, repairs, refits, stocks and aircraft are not
touched. Not in it yet: the player's own losses in the ledger, ships of one
fleet standing in at another fleet's port, and a reserve the player can draw
on. A fault or `WorldFixedFleet=0` leaves DCM's own behaviour.
`tests/WorldFixedFleetTests.cs` checks the ledger alone and the adapter on
DCM's own Order, Ask, Sunk, Write and Read.

`runtime/WorldBaseAccess.cs` with `runtime/BaseAccessRules.cs` is GCO's base
access, for a Career begun at an air base, in a submarine or at a naval base
(`_navbase_` in the start's id: a task force start to DCM, whose first order's
base is the port it commands). The rules are host free, with a versioned saved
form (`mno-base-access/1`, save member `SestAccess`, written before MNO's other
members): which base is closed, which host asks next (distance plus half its
distance from the enemy), for which job, and how long it may take. The adapter
has `Admiralty.FirstOrder` make each job from a start written in memory, after
DCM's own `Written` and `Fits` have agreed to it, so DCM judges and pays it.
`Admiralty.CareerRoom` holds HQ's ordinary offers while a host waits;
`Missions.PortsOf`, `Missions.ReturnToPort`, `Orders.SetCourse` and
`Rebases.Choices` keep the player's own groups and squadrons out of a closed
base, except a group with damage or under 30 % fuel; `CommandTree.SyncSectors`
resets every base's superior at each sync, so earned bases are put back under
the player's post after it. From a sector's command up all bases are open.
Aircraft landing short of fuel and refuelling stops are not gated, and neither
are the side's other commanders. A save without the member has every base open.
A fault or `WorldBaseAccess=0` leaves DCM's own behaviour.
`tests/WorldBaseAccessTests.cs` begins every such start through DCM's own code;
with `SEST_HEIGHTMAP` set to the game's `lowres.raw` it runs on the real coasts.

`runtime/GroundOrderLine.cs` (rules in `GroundOrderLineRules.cs`) puts three
windows in order that Expanded Ground Forces 2.7.1 (Workshop 3847479552) leaves
broken on Dynamic Campaign Mod 1.0.7: the Shipyard's order line with the Request
button, the note under "NATO icons", and the add-on's "Your divisions" button in
the left bar. It changes the window's text after the add-on has, only where the
fault is there. `GroundForcesWindows=0` leaves it out.
`tests/GroundOrderLineTests.cs` covers it with stand-ins on DCM's own windows.

`runtime/GroundCard.cs` (same switch) gives a division's card in the Shipyard its
values and the choice of front and nation back. The add-on hooks sixteen DCM
methods in a row, four are gone in 1.0.7, and at the first missing one it stops.
The add-on's own hooks go where the method still exists; the nations follow the
fronts in one list. An add-on that places its hooks itself is left alone.
`runtime/GroundNames.cs` names divisions for 2028 in GCO ("German", "Russian").
Both were run with the real add-on in `integration/land-warfare/headless` style,
as shop and as Career request; nothing of the add-on may be copied here, so the
suite only checks the words.

`runtime/GroundRequests.cs` (words in `GroundRequestRules.cs`, same switch) puts
right what a Career says about a division asked for. DCM's request is made for
ships: the superior promised it "at Souda Bay in eight hours", could hand over
another nation's division instead, and no ship could be asked for while one
mustered. Now the answer names the front, a division comes as asked or not at
all, ships and divisions are counted apart, and the Requests tab shows its own
flag and nation and, for an offer taken before, which division comes. It works on
DCM's own methods after the add-on's hooks and knows a division by the arrow in
its name. `tests/GroundRequestsTests.cs` runs it on DCM's own Career and window,
with a stand-in for what the add-on writes there.

`runtime/BaseDamage.cs` (words in `BaseDamageRules.cs`) shows what a battle did to
a base. DCM closes the runway of an air base destroyed in a battle the player
fights, but tells it only under the report's Details and in a message that opens
nothing; its "RUNWAY OUT" stamp is for strikes it settles itself. The report now
has the stamp and a RESULT with the hours and what was lost there, also for
battles already in a save; the message opens it; and a base whose runway or
depot is out has a mark, the hours left and a tooltip line on the campaign map.
A message about a strike (bombs, cruise missiles, pallets, ours or the enemy's)
opens that strike's report, which DCM shows once, and never for another
commander's base in a career. DCM's "my command" filter does not learn of it.
Stock and depots cannot be hit in a battle that is played. View only;
`BaseDamage=0` leaves it out. The map part hangs on `CampaignUI.Tick`, not on
`BaseLayer`: a hook there runs its static constructor, which makes brushes long
before the UI library is up. `tests/BaseDamageTests.cs` opens DCM's own report
window; a save as last argument lists every report, message and base it changes.

`runtime/BaseList.cs` (order, search, words and place in `BaseListRules.cs`) gets the
player to a base in one step. DCM opens one by a quick double-click on a symbol of
16 to 21 pixels and takes the symbols off the map when it is zoomed out.

- BASES in the bottom bar, in WEATHER's own style, opens a list of the side's bases
  with a search box. One click on a name, or Enter for the first, calls DCM's own
  `CampaignUI.OpenBase`, so what DCM refuses stays refused and a lesson's
  `note:base:` task is ticked. From far out the map also goes to zoom 6.
- The lesson's base comes first, then a career's own command, then the nearest to
  the middle of the map. The list stands above its button, clear of the lesson card.
- On the map a click on a base that is already chosen opens it. It waits 0.35 s,
  since the second click of a quick double-click would land in the new window.
- A lesson's base keeps symbol, name and brackets at every zoom, and BASES is
  orange until the base was opened.
- Hangs on `CampaignUI.Frame`, not on `BaseLayer` (see `BaseDamage`). Any DCM
  campaign; view only; `BaseList=0` leaves it out. DCM 1.0.4 to 1.0.6 have no such
  bar: it stands down with one log line.
- `tests/BaseListTests.cs` gathers and searches the list in GCO for both sides. The
  window and the clicks need the UI library and are only seen in the game.

`runtime/FlightStores.cs` (rules in `FlightStoresRules.cs`) brings aircraft that have
fired into a battle with what is left. DCM counts a flight's rounds, but a battle's
file names only the loadout, which the game hangs up whole, so a flight on its way
home was armed again. A postfix on `MissionWriter.WriteUnit` adds the game's own
`LoadedAmmunitions` line for the hardpoints that are not full, each aircraft with
DCM's share of the flight's rounds; guns, chaff and drop tanks stay, and a full
flight's battle is DCM's file byte for byte. Rearming stays DCM's, after landing,
with its time and from the base's stock. `FlightStores=0` leaves it out
(`tests/FlightStoresTests.cs`).

`runtime/LauncherShare.cs` (table and rules in `LauncherShareRules.cs`) lets vertical
launchers that are one launcher under several names take each other's missiles. It widens
the one list every stores editor asks, keeps guided missiles to ships with the fire control,
pools a ship's only launcher of a kind, and in the battle lends a swapped cell the sensors
of a launcher that carries that kind as built. A ship whose author gave it missiles steered by
data link counts as able to steer them, also when its sensors lack the game's `DatalinkGuidance`
mark (U.S. Navy 2027's Aegis link). `runtime/SavedLoadouts.cs` adds the line of
saved ship loadouts to the game's stores editor (mission editor, Task Force campaigns) and
DCM's; `runtime/OwnAirLoads.cs` and `OwnAirLoadsView.cs` make a player's own aircraft
loadout one more loadout in the game's memory of the aircraft's file, so that everything
that reads loadouts has it. `runtime/LoadoutLists.cs` finds the lists on the screen, and
looks again when a window gets its ship only after it was made. At a flight deck the saved
loadout on the screen must be the very object in the aircraft's own list: the game looks it up
by reference after it has taken the aircraft from its squadron.
`LauncherShare=0`, `SavedLoadouts=0` and `OwnAircraftLoadouts=0` leave them out
(`tests/LoadoutFlexTests.cs`).

**Own aircraft loadouts for GCO's commanders** (`OwnAirLoadsStaff.cs`). Dynamic Campaign Mod goes by how a loadout's
name begins ("AirToAir", "Strike"). Own ones are called "My_...", so they were for nothing: no commander took them, a
flight with one did not count as fighters and could not be ordered against a base. They are now for what the loadout
they were made from is for, if they have the weapons. The commanders of the player's side take them before the author's;
against ships the longer reach decides, as before. The enemy never picks one, and nobody picks a deleted one or one with
a nuclear weapon. Nothing is saved. `OwnLoadoutsForCommanders=0` leaves it out (`tests/OwnAirLoadsStaffTests.cs`, in
DCM 1.0.7's own code; not run in the game yet).

**Own loadouts in the gallery** (`GallerySheet.cs`, `GallerySheetRules.cs`). Each time the gallery is
opened from the game, the own aircraft loadouts and saved ship loadouts are written beside its page as
`Gallery/my-loadouts.js`, which the page lists in "Your loadouts" and prints on a unit's one-page sheet.
The file is the player's and is never part of a release: build an upload from the repository, not from an
installed copy of the item. Tested by `tests/GallerySheetTests.cs`; not run in the game yet.

`runtime/PalletStrikes.cs` (rule in `PalletStrikesRules.cs`) makes DCM count the
missiles in a pallet box. An aircraft's loadout names the box, and DCM read its
file: 85 kn under the parachute and warhead power 1, so a C-17A strike crossed the
map at 85 kn and sixteen missiles counted as one weak one. A box is told by its
file: its submunition launchers release one round that flies at least twice as
fast. `UnitCatalog.Weapon` gives it the round's flight facts and the power of all;
at the release point the boxes become rounds (postfix on `ShootersEngaged`), and a
box already flying in a save does at the next step. `PalletStrikes=0` leaves it out.
`runtime/SalvosFlyOn.cs` moves missiles in flight on by the hours a played battle
took: DCM's clock stands still meanwhile. They stop a mile short, so DCM's next
step lands them. `SalvosFlyOn=0` leaves it out. `runtime/WorldMovesOn.cs` runs the
clock itself on by those hours, by DCM's own `CampaignSim.Advance`, between the
battle and the campaign map (postfix on `BrokenObjectsWatch.AfterBattle`). Those who
fought hold still meanwhile, what counts from the battle's end is moved on too, and
the clock stops at a new contact; missiles then fly the rest by `SalvosFlyOn`.
`WorldMovesOn=0` leaves it out (`tests/WorldMovesOnTests.cs`). `runtime/BattleSalvos.cs`
(rules in `BattleSalvoRules.cs`) puts a strike's missiles into a battle the player
fights where they pass: DCM builds a battle from ships, aircraft and bases only and
settles `CampaignState.Salvos` by its own dice on arrival. A strike of either side
whose line to its target comes within `BattleSalvosNm` (120) of the battle's centre
is placed as the game's own missiles at the minute the campaign has them there, by
the call the game's developer console uses (`DevModeUtils.createAmmunitionObjectInstance`,
`Container_Launch` without a launcher), at most `BattleSalvosMax` (36) a battle, one
for one. A prefix on `BattleExit.Leave` cuts the strike's `Count` by what was lost,
and by all that entered when its target base stood in the battle (they struck it
there and DCM books that with the battle); the rest flies on and arrives by DCM's
rules. Nuclear and lofted ballistic missiles stay on the map. Nothing is kept in a
save: a missile's place at a minute follows from its line, so a battle loaded again
puts them back. `BattleSalvos=0` leaves it out (`tests/BattleSalvosTests.cs`). `runtime/DecoyRounds.cs` takes the warhead off a
missile whose file says `Power=0` (the MALD decoys): DCM took 0 for unread and gave
it the usual 25 in battles it settles. `DecoyRounds=0` leaves it out. The boxes, the
missiles and the decoys are in `tests/PalletStrikesTests.cs`.

`runtime/StealthStrikes.cs` (rule in `StealthRules.cs`) counts an aircraft's radar
size in strikes DCM settles on the campaign map. `BaseStrikes.PkFactorsAtAircraft`
counts the SAM, the height, jammers and chaff only, so B-2s fell like any jet. A
postfix multiplies the chance a shot by the fourth root of `AircraftSpec.RcsM2` in
m2, from 1 m2 down and never under a tenth; infrared SAMs are left alone. Losses,
expected losses and the AI's choices go through that method, for both sides. It
stands aside when DCM's own answer already changes with the radar size.
`StealthStrikes=0` leaves it out. `runtime/StrikeWording.cs` changes "before they
launched" in DCM's strike reports to "before they could fire their missiles"
(transpiler on `ShootersEngaged` and `StrikePaper.Key`, texts only);
`StrikeWording=0` leaves it out (`tests/StealthStrikesTests.cs`).

`runtime/MissileNetwork.cs` (rules and weapon list in `MissileNetworkRules.cs`) tells
modern missiles in flight where their target is while their side holds it live. The
game shares every contact across a side already; its missiles do not read that
picture. A look every 2 s of game time writes the three values the launcher's own
link writes (`InitialTargetGeoPosition`, `_lastKnownTargetVelocity`,
`_lostGuidanceTime`); the missile's code has no hook. Other authors' guidance goes
first: a missile with a link of its author's own kind (Euromod's SATCOM, link 4) is
left alone, and the feature is off while another mod hooks
`Missile.CalcEstimatedTargetPosition` for all missiles (Euromod's Extended
Guidance). Sources, limits and cost: `docs/network-guidance.md`.
`NetworkGuidance=0` leaves it out. `tests/MissileNetworkTests.cs` takes other
versions' `Seapower-Scripts.dll` as further arguments and checks every member the
feature uses against each, and Euromod's `SATCOM.dll` and `ExtendedGuidance.dll`.

`tests/WorldSidesTests.cs` loads swapped, small, lopsided and random line-ups
with DCM's reader. Lines: "GCO nation choice: start page rebuilt as <id>
(<what moved>)", "GCO nation choice: this line-up was refused ..." with DCM's
own reason.

## The score and the neutral countries of GCO (`runtime/WorldScore.cs`, `runtime/CampaignScoreRules.cs`)

A running score for Blue and Red in Global Command Operations, with GCO's own
sides or the player's, and an opinion of the war for every neutral country.
F11, Campaign, shows both. All values are constants at the top of
`CampaignScoreRules.cs`; a save keeps what happened, never points, so a changed
value also applies to games under way.

| What | Points |
|---|---|
| Enemy shipping sunk, by battle or raid on a lane | +20 a merchant (DCM's merchant is 2 % of what the side's lanes need) |
| Enemy supply ship taken over / abandoned | 40 / 20 on top of the above, so 60 / 40 for a merchant |
| Own shipping lost | -20 a merchant, however it was lost |
| Supplies delivered | +5 for all the lanes need, about a day's work |
| Enemy ships and aircraft destroyed | a fifth of their campaign price |
| Neutral merchant / fishing boat sunk | -40 / -20 |
| Battle within 100 nm of a neutral country's base | -5 for both sides, +10 for the winner |
| A neutral country on the side's part | +2 a day |

- Taken over and abandoned (`runtime/SupplyPrizes.cs`): neither the game nor DCM
  has these states, so the sea is judged once, when the player leaves a battle,
  by one rule for both sides. A supply ship (a civilian ship of a side's lanes or
  convoys, or a replenishment ship) with no fit warship of her own within 20 nm is
  taken over when a warship of the other side is within 2 nm, and abandoned when
  she lies crippled: under 3 kn, with engines or power out or under 40 % of her
  hull left. She goes onto DCM's list of destroyed ships before
  `BattleExit.Leave` settles the battle, so DCM takes her from her side as for any
  loss, and its own report calls her sunk; MNO's message says what happened. A
  ship taken over also joins the captor's merchant fleet, up to what its lanes
  need. Every neutral country's opinion of the captor rises by 3, or 1 for an
  abandoned ship. Battles DCM resolves by itself have none.
- Opinions run from -100 to +100. A country starts up to 20 towards the side
  with more of its GCO partners. A sunk neutral merchant costs 30 with the
  countries within 300 nm and 5 with all others, a boat 10 and 2. Winning a
  battle off its coast brings 5. Each day the opinion drifts half a point
  towards the side ahead on score, and warships within 60 nm of its bases, with
  no enemy warship there, bring 2 more, up to 60.
- From 40 the country is friendly: every six hours it reports enemy surface
  groups within 150 nm of its bases (DCM's `Detection.Datum`) and pays 10
  credits a day, a partner (75) 20, at most 100 for a side. The enemy gets the
  same. A Career commander's points belong to the post, so no credits there.
- A country at 75 or more for three days joins the war on that side, see below.
- Postfixes on `Lanes.RecordSinking`, `LaneFlow.Remember`, `Battles.Keep`,
  `Battles.NeutralShipsSunk` and `CampaignSim.Advance`. The record goes into the
  save behind DCM's own members (`SestGco`); DCM's reader passes over it, so the
  save opens without MNO too. A game begun earlier counts from its next load.

## Neutral countries that join the war (`runtime/WorldNeutrals.cs`, `runtime/WorldSidesJoin.cs`)

Only in a war with the player's own sides that leaves countries neutral; GCO's
own sides have none.

| What | Rule |
|---|---|
| When | Opinion of a side at 75 or more (`WorldNeutralsJoinAt`) for three days. It is announced on the first; if the opinion falls below, it stays out |
| Pace | Two countries at a time at most, three days apart |
| Which side | The one it favours, the enemy's as well. A country never joins against forces based on its soil (US bases in Japan, South Korea, Spain, Italy, Greece, the UK and Kenya), nor the US against its hosts |
| What it brings | All its bases, ships (in port), aircraft, shipyards and buy list, and in the land war its soil and divisions |
| Score | +50 for the side; its opinion and its credits end |

- DCM builds its simulation and map for the bases a campaign opens with, so a
  country joins through DCM's own load: the running campaign is written to text,
  read back with the grown campaign, given the new bases
  (`StateFactory.AddMissingBases`) and forces (`StateFactory.Create`), and opened
  with `CampaignSession.Load`. The player sees one loading screen, at a moment
  with the clock running, no battle and no question open; fast-forward stops for
  it. An autosave is made first. The running campaign is only read until then: on
  a fault the country stays neutral, with one log line.
- The grown campaign is the war's own with the joined countries' rows added. Its
  id, bases, fleets, sea regions, supply links and open fronts do not change.
- The save names joined countries (`SestJoined`, only when there are any), and
  `CampaignSave.Read` gets the campaign that fits the save, also when an earlier
  save is opened from the running game. Older saves read as before. A save with
  joined countries needs this version of MNO or a later one.
- Not brought along: a joined country's named reserves and corps, and patrols
  that were at sea at the start. No text or first order is written for them.
- `WorldNeutrals.SideOf(state, nation)` and `MayStrike(state, side, nation)` tell
  other features who is at war.
- `WorldNeutralsJoin=0`: nobody new joins; saves with joined countries still open.
- `tests/WorldScoreTests.cs` brings India and Russia into a running war in DCM's
  own simulation, runs it on, saves and loads; `tests/WorldSidesTests.cs` loads
  many line-ups with joined countries. The loading screen itself needs the game
  and has not been seen.

## Saves from before a unit was renamed (`runtime/SaveUnitRenames.cs`, `runtime/SaveUnitRenameRules.cs`)

A save of Dynamic Campaign Mod names every ship and aircraft by its unit file,
and DCM refuses a save that names one the game no longer has
(`CampaignSession.RefuseUnknownUnits`: "this game has no ..."), so the Load
button shows the loading screen and falls back to the menu. Modern US Navy
renamed three helicopters in a week (24, 30 and 31 Dec 2026); the owner's
autosave of 30 Dec named `usn_mh-60r_p2` and no longer loaded the day after.

- A prefix on `CampaignSave.Read` replaces each old name in the save's text by
  today's name before DCM reads it. Only whole names, only a name the game no
  longer has (`UnitCatalog.Unknown`), only by one it has. The file is not
  changed; the next save has the new names. Any DCM campaign, not only GCO.
- The list is `SaveUnitRenameRules.Known`. **When an author renames a unit, add
  a row with the campaign fix.** Until the next build, a pair can be shipped in
  `sest_runtime.ini`: `SaveUnitRenames=old>new,old>new`. `SaveUnitRenames=0`
  turns it off.
- `tests/SaveUnitRenamesTests.cs` checks the rules, and the owner's real save
  when its path is given. The hook has not been seen in the game.


### A rename nobody has listed (`UnitRenameGuard`)

The same hook class also reads the campaign itself: a prefix on
`CampaignDefinition.FromText` applies the listed pairs to `campaign.json`, and
then looks for unlisted renames (`SaveUnitRenameRules.Derive`). A unit named
after `"unit"` (a save: `"UnitIni"`) that the game no longer has goes to

1. the one unit with the same name plus one part that the text does not name
   yet (`rnn_ddg_zeven` to `rnn_ddg_zeven_2024`);
2. else, for aircraft only, the one such unit with another last part
   (`usn_mh-60r_p2` to `usn_mh-60r_musn`); a ship's last part is her class;
3. else the plain type where the game has it.

Nothing is found: the name stays and DCM refuses as before. More than
`Most(n)` names missing (3, or one in 200): a mod is off, nothing is replaced.
What was found for a campaign is kept for its saves in the same session.
`UnitRenameGuard=0` leaves only the listed pairs. Not run in the game.

## Nuclear weapons in GCO (`runtime/WorldNuclear.cs`, `runtime/NuclearRules.cs`)

The owner's rule (26 Dec 2026): "Locked until the war escalates". Without it
Dynamic Campaign Mod fires a ballistic missile submarine's missiles as any
land-attack missile, from the first day and for an ordinary strike's damage.
The rounds are those of `integration/nuclear-weapons/weapons.tsv`.

| What | Rule |
|---|---|
| Locked | Both sides, from the start. No strike menu, order or AI plan is offered a nuclear round, and no aircraft a nuclear loadout, all campaign long |
| Released by losing | War will at 30 % of the start or less, and below the enemy's (only while DCM's war will is on) |
| Released by a hit | The side fired on, when the missiles arrive, shot down or not |
| Damage | 90 % of the aircraft on the ground, 60 % of the ships in port sunk and 30 % damaged, runways out for 720 hours; defenders, stocks and depots by DCM's rule at weight 8000 a missile. DCM's air defences may shoot missiles down as before |
| Score | -300 for the first use of the war, -50 a missile (what was fired counts) |
| Neutral countries | -40 with every one for the first use, -5 for each later strike |
| War will | -40 a missile that lands, at most -160 a strike, for the side hit; -60 for the first use |
| Answer | An AI side fires back three hours after a hit, missile for missile, four at most. The player decides for himself |
| Going on | A released AI side that is losing fires one missile twelve hours after its release and again every 72 hours |

- The AI's missiles come from a submarine on the map, or from one that is not:
  DCM takes AI ships it has no use for off the map. That needs a home base the
  side still holds and a boat with nuclear missiles in GCO's force list. They go
  for the enemy base with the most aircraft and ships in reach.
- A group that also carries conventional land-attack missiles strikes with
  those; DCM's order would mix the two.
- The player gets an alert, which stops fast-forward, for every release,
  launch at him and impact. F11 shows both sides' state. The orders menu shows
  a locked entry with the reason.
- The state is kept in the score's record in the save (`nuclear`). An older save
  starts locked. Without `WorldScore` nothing is ever released.
- Hooks: `BaseStrikes.LandAttackLoad`, `AiAllowance`, `Arrive` and `Wreck`,
  `CampaignSim` (made, `Advance`), `UnitCatalog.LoadAircraft`,
  `OrdersMenu.SeaStrikeEntries`. A fault switches it off with a log line, and
  DCM's own rules apply. Off: `WorldNuclear=0`, which gives DCM's behaviour back
  (they can be fired from the first day). `NuclearRelease=0` is the switch for a
  campaign without nuclear strikes: locked for good, on both sides.
- Tested in DCM's own simulation (`tests/WorldNuclearTests.cs`), and played in
  part on 26 December 2026 (`docs/playtests/nuclear-20261226`).

### Missiles ashore (`runtime/LandMissiles.cs`, `runtime/LandMissilesRules.cs`)

The owner (27 Dec 2026): "Land-based ICBMs in GCO. Nuclear strikes there only
come from submarines."

| Country | Site | Missile | Ready | Reach |
|---|---|---|---|---|
| United States | Malmstrom, Minot and F.E. Warren silos | LGM-30G Minuteman III, 300 kt | 10 each | 1,000 to 7,560 nm |
| Russia | Uzhur silos | RS-28 Sarmat, 500 kt | 6 | 2,000 to 8,000 nm |
| Russia | Tatishchevo silos | Topol-M, 1 Mt | 10 | 100 to 5,950 nm |
| Russia | Teykovo mobile launchers | Topol-M, 1 Mt | 9 | 100 to 5,950 nm |
| China | Hanzhong and Chifeng mobile launchers | DF-41, 250 kt | 12 each | 100 to 8,100 nm |
| China | Yumen silos | DF-41, 250 kt | 10 | 100 to 8,100 nm |

- Where they stand and what they hold follows published accounts; that the Yumen
  silos hold the DF-41 is not settled there. The numbers are MNO's own, one ready
  unit each. France and Britain have theirs aboard submarines only.
- Same lock, release, costs, damage and answer as above. A site counts for the
  side its country fights on at that moment; a neutral country's is out of it.
- **F11, Orders, Nuclear missiles** shows both locks and each site, and gives the order: from,
  target, missiles, launch. Launch takes two presses. In a Career the
  missile forces are the player's from the rank that may order the first use.
- An AI side fires from a submarine on the map first, then from ashore, then
  from a submarine that is not on the map.
- A launch adds DCM's own `Salvo`, as `BaseStrikes.Launch` does for a ship, so
  flight, air defences, strike and report are DCM's. The sites are no bases: map,
  land grid and base list are unchanged, a running campaign has them too.
  Missiles fired are not replaced; the count is saved as
  `fired` in the nuclear record.
- No mod in the load order has a Minuteman. `mno_lgm-30g`
  (`world-sandbox/own_aircraft.py`) is the Trident II's file under its own name
  and figures; no unit carries it.
- Off: `WorldLandMissiles=0`. Tested in DCM's own simulation
  (`tests/LandMissilesTests.cs`), not in the game.

### The first use by rank, and strikes on missile sites (`runtime/NuclearAuthority.cs`, `runtime/MissileSiteStrikes.cs`)

The owner (27 Dec 2026): "once you've reached a certain rank in career, it would
make sense to be able to initiate", "attacking strategic sites, such as these. to
negate opponents ability to utilise", and that strikes settled by the campaign
should use what was built for strikes on airfields.

- **Rank.** In a Career, the order on F11, Orders has a Release row from DCM's rank 4 on, the
  one that commands the whole theatre. Two presses; it releases our side only and
  cannot be taken back. A message tells of it when the rank is reached. Release
  itself costs nothing: the costs come with the first strike, as before.
  `NuclearFirstUseRank` sets the rank (0 to 5), 9 = never. As Theatre Commander
  the lock stays as the owner chose it on 26 Dec: locked until the war escalates.
- **Sites as targets.** Each site stands in the ship's, submarine's and aircraft's
  strike menus beside the bases, and in the target list of F11, Orders. DCM
  strikes it as one of its Admiralty's land sites: flight time, air defences,
  release point, fighters met on the way and report are DCM's. The site's order
  has a number below zero (`MissileSite.Order`, never change one) and is in no list.
- **What it does.** One silo per 300 of warhead weight that gets through, one
  mobile launcher per 180 (a Tomahawk has 64); a nuclear missile takes four silos or
  six launchers. What is left cannot be fired for as long as the same weight closes
  a runway in DCM, up to 48 hours; a month after a nuclear hit. An answer that has
  only struck sites to come from waits for them, for up to those 48 hours.
- **Told like an airfield strike.** The report's stamp says "8 LAUNCHERS DESTROYED"
  and its slip "LAUNCHES OUT 48 H"; the strike's message opens it (`BaseDamage`);
  F11 has the counts and the time. Missiles on their way fly on while a battle is
  played (`WorldMovesOn`, `SalvosFlyOn`).
- A conventional strike on a site releases nobody's nuclear weapons. An AI side
  aims every second strike from ashore at a missile site; its aircraft and ships
  do not choose sites. Submarines keep their missiles whatever happens ashore.
- The campaign map has no mark for the sites. Saves from 1.2.15 open; a strike
  under way in a new save finds no target without MNO.
- Off: `WorldMissileSiteStrikes=0`. The weights are MNO's own judgement.
  Tested in DCM's own simulation (`tests/LandMissilesTests.cs`), not in the game.

### Silos built with the Construction Extension (`runtime/BuilderNuclear.cs`)

The Construction Extension for Dynamic Campaign Mod (Workshop 3849094699) lets a side
build silos and launchers. With its options "Strategic warfare" and "Nuclear
warfare" both on, their missiles flew past the rules above: they are salvos of
its own that carry a conventional round's name. In GCO they now follow them.

| What | Rule |
|---|---|
| Lock | `Nuclear.Refusal`, which its windows, AI and battles ask before a launch, says "Nuclear weapons are locked (F11, Orders)" until the side is released |
| The add-on's AI | Never fires nuclear missiles on its own account. MNO decides when an AI side strikes, and its strikes may come from these silos: after submarines on the map and MNO's own sites, before a submarine that is not on the map |
| Release | A side that is losing is released if a silo is all it has; the rank that may order the first use counts it too |
| Costs, answer | As above, each missile that arrives, shot down or not. One with several warheads is one use, counted with its first warhead. One fired in a battle counts when it goes off |
| War will | The side hit loses the larger of the two mods' amounts (MNO's 40, or the add-on's 10 a base and 15 a city and tier), not both. The attacker pays MNO's price for the first use and not the add-on's 5 a warhead. Aimed at open sea or empty land it costs the other side nothing |
| A base in the blast | Devastated as above. DCM's SAM sites no longer shoot the missile down after it has gone off: the add-on's own missile defence came before |
| Left to the add-on | Building, uranium, reach, blast, cities, fallout, missile defence, its escalation, and conventional missiles |

- The player fires from the add-on's own windows. F11, Orders has a line on it.
- The add-on's window before a launch still names its own price for the attacker.
- Its escalation meter reads MNO's 60 for the first use as a heavy blow, so a
  first strike brings "Total war" there.
- Hooks, once a GCO campaign is made: `Nuclear.Refusal`, `Detonate` and `Will`,
  `Strategic.Arrive`, DCM's `BaseStrikes.Resolve`. Without the add-on, or if it no
  longer has these members, nothing is patched and a log line says so. Other
  campaigns keep the add-on's rules. Off: `WorldBuilderNuclear=0`.
- Tested in DCM's own simulation (`tests/BuilderNuclearTests.cs`), with a stand-in
  in the review and with the real add-on (`MNO_CONSTRUCTION=<its folder>`), its
  hooks before and after MNO's. Not in the game.

## Nuclear blasts in battle (`runtime/NuclearBlast.cs`)

The game gives every unit inside a warhead's radius its full Power and looks at
500 colliders at most. For the rounds of `weapons.tsv` the damage now falls with
the square of the distance beyond 0.4 of the radius, to 0.16 at the edge, and
4,096 colliders count. A nuclear missile shot down shows no mushroom cloud.
Other weapons keep the game's rule. Off: `NuclearBlast=0`. Its members are
checked against the game's code; no blast has been seen in the game yet.
- `WorldScore=0` under `[Runtime]` leaves it all out; it is on when the line is
  absent, so the shipped file is unchanged. On a fault it stops with one line.

`tests/WorldScoreTests.cs` installs the hooks on DCM and runs its campaign
simulation without Unity, with stand-in units and an all-sea map, through a save
and a load.

## Satellites in GCO (`runtime/SpaceRules.cs`, `runtime/SpaceOrbits.cs`, `runtime/SpaceStations.cs`, `runtime/WorldSpace.cs`, `runtime/SpacePage.cs`)

The owner (1 Jan 2027): "realism and believable style of information flow", "emphasis
on the satellite system and potential upgrades to it in terms of constellations and
the access to information", and "tactical anti-satellite weapons in a similar sense
to the escalation for nuclear war".

DCM gives each side one KH-11 in any year (a RORSAT and an EORSAT to a Soviet one),
about one daylight look at a place in six days, and its AI plans on the truth. In
GCO, instead:

- **Six services.** Radar, camera and signals satellites fly low; communications,
  navigation and missile warning fly far out. Each side has the 2028 satellites of its
  countries and a few bought from companies. The numbers are MNO's own estimates of
  what matters to a war at sea, not a count of everything in orbit.
- **Passes.** The satellites of a service fly as up to three groups with a swath of
  their own together; cameras need daylight and no heavy cloud. Contacts go through
  DCM's own reports, with the place and time of the look. Routine passes are not told:
  one message in six hours, and only when something new was found.
- **Access by rank.** A task force's commander gets what lies within 500 nm of his own
  forces, 40 minutes after the look; the theatre's commander everything after 8. Every
  commander may ask for a look at an enemy base or a contact's last known place, one
  to six a day.
- **Ground stations.** 41 real ones, struck from the same menus as a base (numbers
  -9101 to -9299, never change one). 2,000 of warhead weight closes one for ten days.
- **What losing them does.** Radar and signals under 40 % of the start: that AI side
  no longer knows where our ships are (`Knowledge.Truth` and `Thin` say no).
  Navigation: cruise missiles do down to 70 % of their damage. Communications: reports
  take up to three times as long, and missiles with a satellite link get no updates in
  a battle. Warning: no early warning of nuclear missiles, and that side's own are
  released at 45 % war will instead of 30 %.
- **Steps.** Jamming from the first day (12 hours, from the command of a sector). New
  satellites from real launch sites for DCM's points. Shooting satellites down once a
  side is at 60 % war will and behind, or the other has done it: from batteries ashore
  or ships with SM-3; the first costs war will and score, and fragments go on hitting
  everybody's. After nuclear release, a warhead set off in orbit, a what-if. What a
  Career officer may not order, headquarters does.
- **An enemy that has to find you.** On in every new campaign (owner, 2 Jan 2027: "realism
  focused"); `WorldSpaceEnemyLooks=0` starts them with an enemy that knows. A running
  campaign keeps what it has, and F11, Campaign changes it while its rules are open.
  `SpaceChinaLooks=24` is the number of China's radar satellites, and as many
  with a camera; 12 is the number MNO 1.2.25 has. A running campaign
  follows it when loaded.
- **With other mods.** Missile sites, nuclear rules, the score and the satellite-linked
  missile families are MNO's own. The Construction Extension (Workshop 3849094699) is
  optional: its satellites fly along, its jammers, warning radars and anti-satellite
  sites count, and those sites wait until both sides' weapons are released
  (`BuiltSpace.cs`, by reflection; none of its code or data is here).
- The rules, orbits and stations use no game or DCM type. The record is kept with the
  score (`mno-space/1`), so a running campaign begins with full fleets.
- Not in it: the burst in orbit and fragments do not hit satellites the Construction
  Extension launched, and the map has no mark for ground stations.
- Off: `WorldSpace=0`; parts of it: `WorldSpaceStations`, `SpaceWeapons`,
  `SpaceNuclearBurst`. Tested in DCM's own simulation (`tests/WorldSpaceTests.cs`,
  with the real Construction Extension under `MNO_CONSTRUCTION`), not in the game.

## Satellites round the globe (`runtime/SpaceViewRules.cs`, `runtime/SpaceView.cs`, `runtime/WorldSpaceView.cs`)

The owner (1 Jan 2027): the flat satellite lines on GCO's map should be "a true 3D
orbital shell around the globe", driven by "the exact same clock and pass state" that
finds ships.

- **Whose lines they were.** `UI.Map.SatelliteLayer` of DCM draws the flat tracks;
  `WorldSpace.cs` only says which passes. In a campaign with MNO's satellites
  `SpaceView.cs` now draws in that layer's place. DCM's switch "Satellite passes" (the
  map's Intel layers, off at first) turns it on and off; `SpaceView` turns it on once,
  the first time, and then leaves it to the player.
- **No model of a globe.** The campaign map is the Earth in an orthographic
  projection, so a point at any height has an exact place on the screen
  (`SpaceCamera.Project`) and is hidden when the Earth is in front of it. The view
  cannot be tilted: straight above its middle, height does not show.
- **Shells**, in Earth radii, in the real order but not to scale: cameras 1.05, radar
  1.08, signals 1.115, Russia's long warning orbits 1.15 to 1.32, far satellites 1.40.
- **One question at a time** (the owner, 2 Jan 2027: "some modernization / revamp", and
  his choice of the full one). Three views in place of eleven switches: *Threats to me*,
  *My coverage* and *All*. In the first two the map has one look (`SpaceViewRules.Focus`):
  the next from the time the map shows, or the one clicked on the timeline. *All* has every
  orbit and a strip only for a clicked look.
- **The timeline** (`SpaceViewRules.Timeline`): twelve hours, a row each for radar, camera
  and signals, a mark for each look of `day.Passes` at the chosen group. Shaded: the longest
  time without a radar or camera over it, whatever rows the player took off. Dragging along it
  moves the time the map shows; the campaign's clock stays. Clouds, and who radiates, are
  not shown for later times.
- **The looks** are worked out for where the group is when each pass ends, along its
  planned route at its present speed on the map (DCM moves ships at three times their own
  speed), with stops and the wait in port (`SpaceRoute`). A ring "You are here at" shows that
  place when it is 20 nm or more away.
- **The strip** is as wide as the swath that finds ships. Its soft ends are ten shapes one
  over the other, each in a layer of its own: one shape does not get darker where it overlaps.
- **The satellites:** a symbol for a group, turned the way it flies: a long antenna across
  for radar, a tube with two wings for a camera, a cross for signals; hollow over night or
  heavy cloud. "Hears your radars" stands at an enemy listener over a force of ours that
  radiates. An amber ring means pictures are on their way; when they arrive, the way to a
  working ground station shows for three seconds.
- **Ships:** a ring that empties in six hours, with what was seen, by which satellites and how
  long ago. Blue round a group whose last report is a satellite's (contact source, place, time
  and count as they stand), only "radar heard" for a listener. Red where an enemy pass saw a
  group the player commands, written where the pass is flown (`WorldSpace.Flown`). Both stay at the
  place of the look; the red ones are not in the save. The ten nearest have words.
- **An enemy chosen on the map** (`WorldSpace.TargetOf`): our looks are then at him, at the
  place of his last report and by the name the player knows, never where he really is. A card
  beside him has the next three with the time the pictures arrive, says when he is too far off for
  the player's rank, and has a button that turns a satellite to him: `WorldSpace.AskFor`, the
  order and the daily number of F11, Orders. Ships and bases; not aircraft or submarines.
- **Launches:** all a warning satellite shows, and the only time those satellites are drawn.
  An amber mark where a ballistic missile of the campaign was launched, for 45 minutes: told
  by how high its file lets it climb (`MaxLoftAlt`) and its speed (`SpaceLaunch.Ballistic`), so
  no cruise missile, nuclear or not, and no Zircon, Kh-22 or HARM, which are as fast. The
  enemy's only while warning satellites of ours work; ground radars alone do not show it. The
  rules have a number for these satellites and no place: where they stand is a picture.
- **When hiding changes nothing:** unless the campaign has "The enemy has to find our
  ships", or is blinded, it knows where they are. The panel says so, or that a look gives
  him the place, and where it is chosen (F11, Campaign).
- **Choices** are in `SEST/satellite-view.txt`. Of the first view's file only "off" and that
  DCM's switch was turned on once are taken over.
- **Cost.** About thirty paths for everything, drawn anew only when the map or the clock
  moved, less often when a drawing is slow. Under 1 ms to work out in the preview (the
  first view: 2 ms); not measured in the game.
- Off: `SpaceView=0`; a fault brings DCM's tracks back. Tests: `tests/SpaceViewTests.cs`
  (against the game's own projection) and `tests/WorldSpaceTests.cs`;
  `tests/SpaceViewPreview.cs` makes a picture without the game.

## A calmer GCO (`runtime/CalmRules.cs`, `runtime/WorldCalm.cs`, `runtime/WorldSituation.cs`, `runtime/SituationPage.cs`, `runtime/WorldBattleSize.cs`)

The owner's wish of 1 January 2027: keep the overview, the planning and dropping into
a battle "after maybe assessing a broader situational scope", with less happening at
once, a style between the theatre commander and one ship's commander, and battles that
are "more efficient". All of it is a choice; the pace of before stays beside it.

- **Which contacts stop the clock.** `CalmPlay.Stops`, asked before DCM's
  `CommandBattles.LeaveToCommanders`. What does not stop it is settled by DCM's own
  count (`CommandBattles.Settle`), unless a trial of that count has us losing a ship or
  seeing one half wrecked: then the player is asked after all. After a contact he was
  asked about, six hours in which only carriers, landings and his own picks are.
- **Less news.** Economy, production and supply notes go to the log, one decision memo
  a day, one order from HQ at a time below fleet command, and a summary every morning.
- **The enemy.** DCM's `Rhythm.Table` is slowed while a calm campaign asks for it and
  put back for any other. At the start each sea opens in its turn, the player's first.
- **The start.** A Career with a task force begins as task group commander, through
  DCM's own promotion paper. Submarine, air base and naval base starts do not change.
- **The board.** F11, Situation: three coming fights at most, from the side's own
  contact reports (none older than 12 hours), never from what only the game knows. A
  choice there is about one fight, these groups of ours against those of his: another
  enemy of the same group is asked about as ever, the choice is used up when the two
  have met, and it is forgotten after two days (`CalmPlay.Pick`). Left to the commanders
  at DCM's own pace, its report and messages come as they do there.
- **In line with the satellites.** The board says how well each side's satellites see
  the sea and whether the enemy knows where our ships are, and orders a satellite look
  at a coming fight, out of the same looks a day by rank as F11, Orders. In a calm
  campaign what satellites find goes into the morning summary instead of messages of
  its own. With `WorldSpace=0` the board has none of this.
- **Battles.** In "Compact" campaigns about 15 ships and aircraft a side join, one
  carrier group and one airfield each; whoever is in contact always does. Four kinds
  get an objective and a briefing line: convoy escort, surface action, raid on a base,
  submarine barrier. The enemy is placed at most one hour's sailing from where the
  campaign has him, and losses go back to the campaign as before.
- `CalmRules.cs` uses no game or DCM type; the record is kept with the score
  (`mno-calm/1`). A campaign from before plays on as it did until the page is changed.
- Not in it: groups that arrive during a battle. What DCM's count says before a fight
  is settled is a forecast, not a promise.
- Off: `WorldCalm=0`, `WorldBattleShapes=0`; `WorldCalmChosen=1` has the first page
  say "Calm". Tested in DCM's own simulation (`tests/WorldCalmTests.cs`), not in the game.

## The F11 window of the GCO map (`runtime/WorldOperations.cs`, `runtime/PageBoard.cs`, `runtime/PageChoice.cs`, `runtime/PageOrders.cs`, `runtime/WorldRules.cs`)

The owner, 2 January 2027: "The F11 menu, I feel, should be refined and also maybe limited in terms
of what you can do and change, but I do like it in its depth", and then the choice "New layout,
settings locked". Nine pages became five, and nothing that was told is gone but two lines: the list
of other mods in use, and "Orders on both sides", which counted what the enemy builds.

| Page | What is on it |
|---|---|
| Situation (F11 opens here) | What needs the player, his fights and action zones, Admiralty tasks, his orders under way, who can see whom |
| Forces | Ships, aircraft ashore, troops, and the fronts of the land war |
| Orders | One line for each order he can give; opened, it has the page to itself. Those above his rank stand under "Not yours yet" with whose they are |
| Costs | The cost board, unchanged |
| Campaign | Progress, score, ribbons, the campaign's rules, how he likes to play |

- **The window is called War Room** and has a row of that name in the map's left bar, over Victory
  (`WarRoomButton.cs`; it was the small box "Combat Costs" under Economy). It opens and closes the
  window as F11 does and is lit while the window is open. Fly Out (`WorldRestation.cs`) is a row
  under Fleet. Both are made by `CampaignBarRow.cs`, which takes the whole look from DCM's own
  Economy row, so there is no copy of its styles here; on a bar without such rows they are the
  small boxes they were. F11 in a battle keeps its name, combat costs.
- **A line with something to choose** is a `PageChoice`: names side by side, a list with a line to
  type in from nine names on, buttons, or a value with a lock. A name that cannot be had now is grey
  and the window's last line says why. A list that is open is not redrawn under the mouse.
- **The eight settings that change the war** (five of the action zones, whether the enemy has to find
  our ships, how often he and our other commanders send troops) are free for the first 72 hours of
  campaign time and then fixed (`WorldRules`). The hours begin with the clock's first step, in a new
  campaign and in one begun before this. The player is told then, and again 12 hours before the end,
  which also stops a "Forward a day" or "a week". "Fix them now" does it at once. The date is kept
  with the score; a save without it has its three days to come. `WorldRulesFixed=0` leaves all free.
- **Comfort stays free:** pace, size of battles, who fights the battles for a place, roads on the map.
- **Another plugin's part** (MNO Ground War) joins through `WorldOperations.Page`.
- F11 in a battle has not changed.

Tests read the pages without a window (`tests/PageView.cs`).

## Action zones in GCO (`runtime/ZoneRules.cs`, `runtime/WorldZones.cs`)

The owner's wish of 1 January 2027: a sandbox of "different action zones", with escalation,
enemy capability and chance in them, and the freedom to "pick and choose which ones you
want to engage in and how". They stand first on F11, Situation.

- **A zone** is a place within 600 nm of the player's forces: a supply lane, open sea, a base of
  ours or a port of his. It says what threatens it and how strong he is said to be, which is
  right six times in ten. A satellite look confirms it.
- **What to do with it.** Take it, leave it to the other commanders, or let it go; after 72 hours
  it has passed. Taken, there are up to two ways in: sink him, or hold the area, cover the lane,
  guard the base or raid his lanes. Only ways DCM itself finds the player's forces fit for are
  offered (`Admiralty.Fits`).
- **The enemy is real.** GCO has no patterns to make new groups from, and MNO makes up no ships: his
  group comes out of his own fleet within 1,200 nm, either one at sea on patrol or ships that lie in one
  port, put together as DCM's own screens do it (`Orders.FormTaskForce`). Once the zone is
  taken or left to others it patrols there by DCM's own patrol task, and goes back to DCM's commanders when the zone is over. A
  zone is only reported where somebody of his could come, and the strength on the page is that
  group's, against the player's strongest group at sea. Submarines are counted.
- **The order** is one of DCM's own, so its progress, points and deadline are DCM's. Harder zones pay more.
- **Escalation.** Submarines and small groups first, then stronger ones, carrier groups, and everything in
  company: by the days since the first zone, by what he was let have, and by satellites or nuclear
  weapons being released. Losing or passing a zone makes him stronger in those waters, a win weaker.
- **Settings** on the same page: how many at a time (off to four), his strength, what he may send,
  how it escalates, and how often a new one comes. On with three in a campaign begun as "Calm"; off in any other
  until asked for.
- `ZoneRules.cs` uses no game or DCM type; the record is kept with the score (`mno-zones/1`). The
  same campaign draws the same zones.
- Off: `WorldZones=0`; it needs `WorldCalm`. Tested in DCM's own simulation, not in the game.

## Forward a day in GCO (`runtime/WorldSkip.cs`)

The owner's wish of 1 January 2027: "being able to skip set time sets forward". Dynamic
Campaign Mod has a fast-forward (FAST-FORWARD, top right: until something needs the player,
or to a date within 30 days) that stops, settles and reports by its own rules. This adds to
the head of its menu, in GCO only:

- **Forward a day:** DCM's run to the same hour tomorrow, after an autosave.
- **Go on to ...:** to that hour, after something has stopped the run on the way.

In a run begun with them, decorations and newspapers wait for its end, and so do HQ's offers,
which would lapse after twelve hours: they are kept open until twelve hours after the run. An
offer with a time limit of its own (a rescue), a base to defend and a counter-landing stop it,
as does everything else that stops DCM's run under Options. DCM's own buttons are unchanged.

- Off: `WorldSkip=0`. It does not need `WorldCalm`, but in a calm campaign far fewer contacts
  stop it. Tested in DCM's own simulation; the buttons have not been seen in the game.

## Forward a week in GCO (`runtime/WorldWeek.cs`, `runtime/WeekRules.cs`)

The owner's choice of 1 January 2027: a week with standing orders, and one report at the end.
"Forward a week", under "Forward a day", unfolds the orders; a press on one takes the next
choice, "Start the week" makes an autosave and begins DCM's run to the same hour in seven days.

| Order | Choices (first = at the start) |
|---|---|
| Fuel and missiles | to port at 40, 50, 60 or 30 %, or never |
| Contacts | fight when stronger (by a quarter); only to protect; avoid |
| Orders from HQ | wait for me; staff takes what fits |
| Base attacked, ship lost | wake me; let me sleep |
| War will | wake me when down by 100, 150 or 50; never for that |

Once an hour of the campaign the staff looks round and gives the orders the player could give
himself, by DCM's own methods, to the groups that are his own to command:

- **To port** at the level, or when the range left is under one and a half times the way there;
  out again when full, or after two days; then back to its old task. Missiles alone send a
  group home once in five days. Landing groups are left alone.
- **Breaking away** is DCM's own attempt and can fail. An enemy group not yet identified counts
  by its number of ships. Groups that escort, cover, guard, or hold an area or target for HQ
  stand unless the order says avoid. An important battle (DCM's own measure) is never the staff's.
- **HQ's orders** it takes: submarine hunts, lanes to cover and areas to hold, each by one idle,
  sound group that is strong enough and can be there in time; three at once at most. An
  operation only where a commander below can carry out its first phase in full.
- **Not stopping the week:** a group without orders, low fuel or missiles, the next phase of an
  operation. Decisions, lost bases, landings, peace offers, intelligence warnings and important battles always do.

The last line of "While you were away" says what the staff did; each step is in the message
log. The record is saved with the score (`mno-week/1`), so a group in port is not forgotten
when a week is cut short: the next one sends it back to its task.

- Off: `WorldWeek=0`; it needs `WorldSkip` and `WorldScore`. Tested in DCM's own simulation, not in the game.

## Time compression (`runtime/WarpSteps.cs`, `runtime/ContactClasses.cs`, `runtime/WorldPlanning.cs`)

Owner, 2 January 2027: "Smooth the gameplay through high time warp". Three switches in
`sest_runtime.ini`, each 1 by default and 0 for the way it was.

| Switch | Where | What it does |
|---|---|---|
| `WarpSteps` | Battles, 4x to 10x | The game makes ten steps a frame at 10x however slow the frame is. Under 30 frames a second it now makes five of double length (three at 5x), one more at a time once there is room. No step is longer than the game's own at 20x. Above 10x nothing changes. |
| `ContactClasses` | Battles, every speed | Once a second the game compares each new detection with all unit classes (about 4,000 here). The answer is worked out once for each signature and is the same. |
| `WorldPlanning` | GCO's fast-forward | Each half hour of campaign time the computer's side looks for group patterns (`groupTemplates`), which GCO does not have, by counting its whole fleet about two hundred times. That search is left out in a campaign without patterns. It stands down when Dynamic Campaign Mod's `Cast.Decide` is another one than was read. |

- `WarpTests` compares the classes with the game's own rule; `WorldCalmTests ... Planning` runs the same
  war with and without the search and compares the saved games letter by letter.
- Not seen in the game. Play test: `docs/playtests/time-warp-20270102.md`.
- Not MNO's, and left alone: sensors, the computer's tactics and flight in the game; Dynamic Campaign
  Mod's 50 ms of simulation a frame while it fast-forwards, and the rest of its planning round.

## Ground missions of GCO (`integration/ground-war`)

A plugin of its own, `MNO.GroundWar.dll`, with its own README. It uses this
plugin's classes (`InternalsVisibleTo` in `RuntimeFixesMod.cs`) and keeps its
record in the score's (`CampaignScore.Part`), so the two are built and shipped
together.

## The land war of GCO (`runtime/WorldLandWar.cs`, `runtime/LandWarRules.cs`)

Dynamic Campaign Mod (DCM) fights the land war of `integration/land-warfare`.
MNO adds what neither DCM nor Expanded Ground Forces does, beside both:

- **Reinforcements on their days.** DCM counts a named group's days from the
  opening of its front and sends its first division at that moment, so all
  thirteen groups of GCO came within the first hour. "3 in 9 days" now arrive on
  days 3, 6 and 9, one "in 14 days" on day 14. Written is DCM's own saved start
  of the count (`FrontReinforcementState.WaveFrom`), before `LandBattle.Wave`
  first looks at it. What has arrived in a campaign already begun stays.
- **The next free division is the player's choice.** Blue raises one every two
  days, Red every three, in a fixed order of nations. On the page the player sets
  nation, kind and front; `LandBattle.ProduceFor` then calls DCM's own `Produced`
  with them. The choice stays until it is changed. A mechanised, marine or
  airborne division takes 1.25 times as long as infantry, armour 1.5. Where it
  cannot be met DCM's order goes on and the page says why. Not in a Career, where
  the army decides, and not for the computer's side.
- **American divisions embark at home.** DCM ships from a nation's first main
  base by name, for the US Bahrain. Fronts between 100 W and 70 E are served from
  Norfolk, the others from Puget Sound, or the other one when the first is lost.
- **F11, Forces.** For each front fought: who attacks, the ground, own supply
  and what brings it, bases in danger, and what ships and aircraft can do about
  it; then the next free division, the reinforcements with their dates and the
  divisions at sea. Of the enemy it tells what DCM's Fronts window tells in the
  fog of war, and never his reinforcements. It shows in every DCM campaign with a
  land war; the choice and the dates are GCO's.

Expanded Ground Forces buys divisions besides and leaves these alone. When a mod
patches `ProduceFor` or `Produced` itself, the choice is closed and the page says
so. The add-on also keeps an order for air support open on every front for years,
and lets more aircraft count than DCM's eight: beside it the page says "Standing
air support" and how many aircraft are on it, with no end and no limit. The choice
is kept in the score's record in the save (`land`), so it needs `WorldScore`. A
fault switches it off with a log line, and DCM's rules apply. Off:
`WorldLandWar=0`.

`tests/LandWarTests.cs` runs it in DCM's own simulation on GCO's land map, from
both sides, through a save and a load. Not seen in the game yet.

## DCM's commander book for GCO (`runtime/WorldCommanderBook.cs`)

Dynamic Campaign Mod 1.0.4 reads a campaign's navies, traits and portraits
from `<mod>/commanders/navies.json`, `commanders/traits.json` and
`portraits/manifest.json` three folders above its `campaign.json`
(`CommanderBook.ForCampaign`), and its awards from `<mod>/career/awards.json`
(`AwardBook.ForCampaign`). When that mod has no commanders folder both try
the public static string `CommanderBook.Fallback`, and with that empty they
use the built-in books: one generic navy ("navy"), no traits, no portraits.
DCM itself never assigns the field. GCO ships in SEST's folder, so its Career
page said "This navy has no portraits yet" and listed no strengths or flaws.

`WorldCommanderBook` sets `CommanderBook.Fallback`, once, to the folder of the
loaded DCM image (`BetaAssemblyPolicy.OriginalLocation`, never a fixed path),
so GCO reads DCM's 29 navies, 44 traits, 86 portrait entries and awards where
they are. Nothing of DCM's is copied, shipped or patched: one field is written.
It is set as DCM's assembly loads, before any of its code runs, or at once
when DCM is already loaded; `GameMain.Update` every 2 s is the fallback.
`CampaignDefinition.Load` asks `ForCampaign` every time the campaign menu
lists a campaign and again when one is started (`CampaignMenuPatch.Start`),
and a save is attached to that fresh definition, so no definition read
earlier with the built-in book is kept. The field is written only when the
image is the inspected one (b816459d), the field, `Builtin` and both lookups
are as captured, the field is empty and `commanders/navies.json` is beside the
image; after the write DCM's own two lookups are run once, and the write is
taken back when either throws or still answers with the built-in book.

Known effects, all DCM's own behaviour with a real book:

- The field is global. Every dynamic campaign whose mod has no commanders
  folder gets DCM's book, which is what the field is for. With a real book
  `CampaignDefinition.Load` checks each fleet's `navy` and every
  `sectorNavies` value and refuses the campaign ("... names the navy ...,
  which commanders/navies.json doesn't list.") for an id the book lacks; with
  the built-in book it checked nothing. GCO's ids (usn, rn, jmsdf, ran,
  soviet, plan) are all in DCM's book; `tools/tests/test_world_commander_book.py`
  pins every dynamic campaign in the repository. A third-party campaign with
  an unknown fleet navy would be listed as unable to start;
  `WorldCommanderBook=0` restores it.
- Career navies (`PlayerCommander.NavyOf`, DCM's data): US usn, UK rn, France
  marine_nationale, Japan jmsdf, Australia ran, China plan. DCM's book has no
  navy for India, Russia or Iran, so they take the first navy of their side's
  nations: India usn, Russia plan, Iran plan. SEST adds no mapping here
  (since 26 Dec `WorldCommanders.cs` gives India and Iran their own, `addNavies` below).
- A Career or Theatre save made under the built-in book stores the navy id
  "navy". It still loads: DCM null-checks every lookup of a stored id. The
  player's navy becomes his nation's (as above) and an already drawn
  commander is shown with the book's first navy (usn) for his rank names; new
  commanders come from the real navies.

`WorldCommanderBook=0` under `[Runtime]` leaves the field empty (on when the
line is absent; independent of every other switch). One line per launch says
what was done, each starting "commander book: ": "switched off
(WorldCommanderBook=0)"; "Dynamic Campaign Mod is not loaded; nothing set,
and it is set when the mod loads"; "CommanderBook.Fallback set to <folder>";
"already set to Dynamic Campaign Mod's own folder"; "not set:
CommanderBook.Fallback is already <value>, set by another mod"; "not set: the
loaded Dynamic Campaign Mod is not the inspected 1.0.4 image (b816459d)";
"not set: <folder>/commanders/navies.json is missing"; "not set: Dynamic
Campaign Mod could not read its own book"; and "commander book unavailable;
..." on any other fault. `BetaApiTests.WorldCommanderBook.cs` pins the field,
its two readers and the load path in the image; `WorldCommanderBookTests.cs`
runs every branch on DCM's own `ForCampaign` and `Load` with the shipped GCO
campaign (portrait pictures are not in the repository: manifest entries only).

## Russian commanders from DCM's Soviet navy (`runtime/WorldRussianNavy.cs`)

Owner, 29 Nov 2026: on by default. Dynamic Campaign Mod's commander book
(`commanders/navies.json`, 29 navies in 1.0.4 and 1.0.5) has a navy for
"Soviet" and none for "Russia". `CommanderBook.NavyOfNation("Russia")` is
therefore null, and DCM gives a Russian Career officer the first navy of
their side's nations: in GCO and its regional cuts that is China's, so they
got the PLA Navy's names, ranks and portraits.

`WorldRussianNavy` puts one Harmony prefix on `CommanderBook.NavyOfNation`:
when the nation asked for is "Russia", no navy in that book lists Russia and
one lists Soviet, it asks for "Soviet". Nothing else changes. No file or book
is edited; a book that gains a Russian navy is used as it is; a Career
officer whose save holds a navy keeps it (`PlayerCommander.NavyOf` reads the
saved navy before the nation); Iran and India still take their side's first
navy, as DCM decides. The nine methods that call `NavyOfNation` (Career setup,
start screen, player, allied and enemy commanders, awards, the newspaper) get
the Soviet navy for Russia. Methods that read a navy's nations themselves
are left as DCM wrote them, so the Admiralty's org chart and the intel
dossier show the Soviet navy's first nation for these officers, as they
already do for GCO's Russian fleets (whose `navy` is `soviet`).

A second prefix, on `CampaignState.NationOf(side, nation)`, does the same for
ships. The older Russian classes (Delta IV, Oscar II, Udaloy, Ropucha and
others) register the game's Soviet key, which no side of a 2028 campaign
lists, and DCM then answers with the side's first nation, so Russia's missile
submarines were Chinese. Asked for Soviet on a side that lists Russia and not
Soviet, it answers Russia. It checks its own four members, logs one line that
starts "Russian ships: ", and either prefix works without the other. A group
already in a save keeps the nation the save holds. Navies that sail other
borrowed hulls say so in campaign.json (`world-sandbox/force_nations.py`).

It binds as DCM's assembly loads, or at once when DCM is already loaded, with
`GameMain.Update` every 2 s as the fallback, and only on a DCM image whose `NavyOfNation`,
`CommanderBook.navies` and `NavyDefinition.nations` are as captured.
`WorldRussianNavy=0` under `[Runtime]` leaves DCM's choice in place. One line
per launch, each starting "Russian navy: ": "switched off
(WorldRussianNavy=0)"; "Dynamic Campaign Mod is not loaded; nothing hooked";
"CommanderBook.NavyOfNation hooked on Dynamic Campaign Mod <version>"; "not
hooked: ..." with the reason; then one line the first time a Russian lookup
is answered with the Soviet navy. `BetaApiTests.WorldRussianNavy.cs` pins the
method, its test, its nine callers and the readers of a navy's nations;
`WorldRussianNavyTests.cs` runs DCM's own `NavyOfNation`, `Load` and
`PlayerCommander.NavyOf` on the shipped GCO campaign and on the two retired
regional cuts (see below). It hooks Bungalow's DCM: permission
draft 42 asks for it, and it comes out if the author says no.

## The two regional cuts of GCO are retired (`tests/fixtures/retired-gco-campaigns`)

GCO: Northern Flank 2028 (`sest.world_sandbox_2028.northern_flank`) and GCO:
Northern Sea Route 2028 (`sest.world_sandbox_2028.northern_sea_route`) were
second and third Dynamic Campaign Mod campaigns cut from GCO's generated
`campaign.json`. Owner, 22 Dec 2026: GCO is the one dynamic campaign and both
cuts leave in the update after 1.2.3. Their builders and pack folders are
gone; the fourteen Arctic bases, seventeen forces, five patrols and twelve
sea lanes Northern Sea Route added are in GCO itself
(`integration/world-sandbox/arctic_theatre.py`, held by
`tools/tests/test_arctic_theatre.py`), and the Arctic story is the standard
campaign Northern Watch (`integration/campaign/northern_watch`).

Not yet done in the runtime: `runtime/GcoCampaigns.cs` still lists both ids,
so SEST's GCO presentation would still apply to them, and the runtime tests
that load a regional cut with DCM's own `CampaignDefinition.Load`
(`WorldClimateTests`, `WorldRussianNavyTests`) read the last built copies
kept under `tests/fixtures/retired-gco-campaigns`. Drop the ids, those test
cases and the fixture together in the next runtime version.

## GCO's look for DCM's commanders (`runtime/WorldCommanders.cs`)

Owner, 16 Dec 2026: "Portrait 17" (ball cap, working jacket) and "Portrait 13"
(flight suit) don't look like commanders; fewer US faces, even it out; the
strengths and flaws should read like modern engagements. The Career page
numbers a navy's pictures in DCM's manifest order, so those are `usn_17.png`
and `usn_13.png`. GCO keeps DCM's book (above); this changes, in memory and
for a campaign in this pack only, the book DCM attaches to the campaign's
definition. Nothing of DCM's is copied or changed on disk.

The data is `integration/world-sandbox/gco_commanders/commanders.json`
(its `_about` says what each part means); `build_gco_commanders.py` checks it
against DCM's book in `mods-source/3813157776` and ships it as
`gco_commanders/manifest.json`:

- `dcmPortraits.hide`: 19 DCM pictures a 2028 flag officer or post captain
  would not be painted in (working dress, flight kit, the 1968-85 Canadian
  green), each with its reason and the SHA-256 of the picture as reviewed on
  the PC on 16 Dec (DCM 1.0.5). A picture is left out only while the file on
  disk still has that hash, so one the author changes is shown again until it
  is looked at. A navy never loses its last picture: when every picture of a
  navy is listed, those marked `fallback` stay (else all of its own); the
  Royal Canadian Navy kept `rcn_02` that way until it had pictures of SEST's.
  US 19 -> 14, JMSDF 4 -> 2, PLAN 6 -> 4, RN 5 -> 3, Soviet/Russian 14 -> 11,
  RAN 3 -> 2, before SEST's are added.
- `portraits`: SEST's own pictures (`mno_*.jpg` or `.png`, 384 x 480 like
  DCM's), added for a navy, rank and years. Since 26 Dec these are 294
  paintings of invented officers for GCO's 43 navies, from sheets the owner
  made with Google Gemini. `cut_gco_sheet.py` cuts the sheets by
  `gco_commanders/sheets.json`, which also lists the repeats left out and the
  cap badges of republics whose royal crown is painted out; its text says
  how to swap a nation's row for a new sheet. A photograph needs a free
  licence, credit and source page (`make_gco_portrait.py`). Since 2 Jan 2027
  all 211 portraits are redrawn in one painted style, 176 of them from
  photographs of real officers in 39 navies (`take_redrawn_portraits.py`,
  `"redrawn"`); `kind` still says what a portrait was made from, and the
  read-me gives each photographer, licence and source.
- `women`: women's first names (and the woman's form of a surname) for a navy
  with a woman's portrait (`"sex": "f"`). DCM's lists are men's names, and it
  draws name and face apart; `WorldCommanderWomen.cs` keeps them together
  wherever DCM names or pictures an officer, and `WorldCommanderName.cs` on
  the Career page. If a DCM member it binds is not as captured, only the men's
  pictures are added.
- `traits` and `navies`: new name, text and enemy text, the three fields DCM's
  own campaign `wording` changes (CampaignWording.Apply). What a trait does is
  DCM's code: every text still states the trait's effect. 27 traits are
  renamed or reworded for a 2028 war (Missile adherent -> Long-range striker,
  Craven -> Risk-averse, Fighter director -> Air battle manager, ...), and the
  enemy dossier lines say they/their. The navy `soviet`, which GCO's Russian
  fleets use, is named the Russian Navy.
- `addNavies` (26 Dec): navies for the 21 GCO nations DCM's book has none for
  (India, Iran, Pakistan, Spain, Brazil, ...). DCM gave their officers the
  first navy of their side, else the book's first: "United States Navy" and
  its faces for an Indian captain against the US and China. Each has its name,
  ranks and invented officers' names; they stand after DCM's own, and one is
  left out once DCM's book lists its nation. Their portraits are SEST's, under
  their id. An officer already in a save keeps the navy in the save.

Why at run time and not as GCO's own `wording`: DCM refuses to load a campaign
whose wording names a trait its book lacks, so a DCM update that renamed one
would stop GCO from loading; here an unknown id is reported and skipped, and
on an image that does not fit (`data/dcm-contracts.json`) GCO keeps DCM's book as shipped.
Portraits have no wording at all.

How: a postfix on `CampaignDefinition.FromText` (the campaign menu's listing,
the start and every save attach to a definition made there) gives a
definition whose `FilePath` is inside this pack a new `CommanderBook`: DCM's
navies and traits, shallow copies of those reworded, the portrait list less
the hidden pictures plus SEST's, and DCM's `PortraitsPath`. DCM's cached book
and its own campaigns are never changed. DCM finds a picture as
`<PortraitsPath>/<file>` for others (`CommanderBook.PortraitFile`) and
`<PortraitsPath>/<file name>` for the player's own choice
(`PlayerCommander.PortraitPath`), so two postfixes answer `mno_*` names
with this pack's `gco_commanders` folder, and a third does for the picture
beside a signed message (`EventSenders.Paper`); they are installed only when
the manifest lists a SEST picture. DCM 1.0.4 has neither `FromText` nor
`PortraitFile`; there the feature is not installed and says so.

`WorldCommanders=0` under `[Runtime]` turns it off (on when the line is
absent). Log lines start "commanders: ": "switched off (WorldCommanders=0)";
"<folder> is missing"; "Dynamic Campaign Mod is not loaded; nothing
installed, ..."; "installed on Dynamic Campaign Mod
CampaignDefinition.FromText; ..."; "not installed: ..."; then once per
campaign "<campaign folder>: N of DCM's 86 portraits left out; ...".
`WorldCommandersTests.cs` runs it on DCM's own `Load`, `Portrait`,
`PortraitFile` and `PortraitPath` with the shipped GCO campaign and manifest
(stand-in pictures); `tools/tests/test_gco_commanders.py` checks the data.

### Another campaign mod's portraits (`external`)

Player Spectre via the owner, 18 Dec 2026: Pacific 2027's commander portraits
in GCO, for more variety. Pacific 2027 - Dynamic Campaign (TofuFallingFromSky,
Workshop 3820272150) is a DCM fork with its own assembly
(`DynamicCampaignMod.Fork`, namespace `DynamicCampaignModFork`) and a
`portraits/manifest.json` in DCM's format plus `role` and `sex`: 133 painted
faces, 384 x 480. The manifest's `external` entry names it; the runtime reads
it in place from that mod's own folder (beside its loaded assembly, else the
Workshop folder of that id beside DCM's), only while its assembly is loaded
and `WorldCommandersPacific2027=1` is under `[Runtime]`. Off when the line is
absent, and no shipped `sest_runtime.ini` turns it on until TofuFallingFromSky
agrees (permission draft 50). Nothing of Pacific 2027 is copied into MNO.

Only the navies DCM's book has are added (usn, plan, jmsdf, soviet, ran,
rokn, rocn, philippine; its air forces, armies, rocket force and KPA navy are
not DCM navies), less the `aviator`, `airbase_staff` and `ground` faces
(flight kit, army and air force dress) and faces tagged `sex: f`, since DCM
1.0.5 names its commanders from men's first names only. On Pacific 2027 1.0
that is 58 of its 133: US 7, PLAN 19, JMSDF 8, Russian 5, RAN 3, ROKN 6,
ROCN 6, Philippine 4. Each entry is named `ext_pacific_2027_<file>.png`; the
same two postfixes answer those names with the picture in Pacific 2027's
folder (and nothing once it is gone). Lines: "<title> (...) portraits on
(...=1)" or "off" at start; per campaign "N of <title>'s M portraits added
from <folder> (navy n, ...)", "<title> is not loaded, so none of its
portraits" or "... is loaded but its portraits/manifest.json was not found".
The test loads a stand-in assembly named `DynamicCampaignMod.Fork` beside a
fork-format manifest (an aviator, a face tagged f, an air force, a missing
file and a `../` path are left out; switch off adds nothing; folder gone adds
nothing).

## Photo card and chart for GCO's generated battles (`runtime/WorldBattleBriefing.cs`)

Owner, 29 Nov 2026: every battle GCO generates should open like the hand-built
missions, with a real, credited photograph above the order and a drawn chart
beside it. Nothing here has been run in the game; the facts are read from the
two images.

Dynamic Campaign Mod 1.0.4 writes each battle when it is fought.
`MissionWriter.Write(BattlePlan plan, string title, string folder, ...)`
(public static, one caller, `BattleSession.WriteMission`) creates
`<folder>/battle_<id>.ini` and, when the plan has a `Briefing`,
`<folder>/battle_<id>_briefing/BriefingText_en.xml`: one text-only `<Grid>`
from `BriefingPaper.Body`. It names that file as `MissionBriefingLeftPane`
under `[Language_en]` and writes no right pane. The game mounts the sibling
`<mission>_briefing` folder as `missions/_briefing`
(`FileManager.ResolveMissionFolders`, `MountMission`), loads every `*.png`,
`*.jpg`, `*.bmp` in it under its file name without extension
(`MissionBriefViewModel.LoadAssets`, hence `{Binding Assets[<stem>]}`), and
shows `missions/_briefing/BriefingMap_en.xml` on the right when that file
exists (`ResolvePanes`). So files added to that folder are enough: no ini key
is written.

`WorldBattleBriefing` is a postfix on `Write`, by reflection, for a campaign
whose id starts with `sest.world_sandbox_2028.regional` and for no other:

- **Photo.** The pack's `gco_briefing/manifest.json` maps unit types to
  credited photographs (below). The card takes the photo of the first of the
  player's own ships or submarines that has one, then aircraft, then the same
  for allied units under the player's side; failing that, one from the pool of
  the player's navy (photos mapped only to that nation's units); failing that,
  none, and the card stays DCM's text. Never an enemy unit's photo. The
  caption is the manifest's credit line: the photo's own label, its creator
  and its licence, exactly as `build_pack.banner_xml` prints it.
- **Left card.** `BriefingText_en.xml` becomes
  `<StackPanel><Image Source="{Binding Assets[sest_banner_<id>]}" Width="900"
  HorizontalAlignment="Left"/><TextBlock ... Text="<credit>"/>` followed by
  DCM's file byte for byte and `</StackPanel>`: the form of the shipped
  mission cards.
- **Chart.** The base chart in which `Engagement.Point` lies furthest from an
  edge is copied in as `sest_gco_<tile>.png` and shown enlarged one to three
  times about the battle, clipped by a `Grid ClipToBounds="True"` (the game's
  own wrapper uses the same). A `Canvas` over it carries the title block (the
  order's subject; "SEST GCO | date time | position"), one mark and label per
  own group (`BattleUnit.Position`, grouped by `GroupName`), DCM's own
  estimate of the enemy as an area (`Engagement.Estimates` centre and radius,
  else `TheirShownAt`; a true enemy position is never read for the chart), a
  scale bar, a legend and a world locator (`sest_gco_locator.png`) with the
  view boxed. Only `Viewbox`, `Grid`, `Canvas`, `Image`, `Border`,
  `StackPanel`, `TextBlock` and `Ellipse` are used, all of which vanilla
  briefing pages use.
- **Fail closed.** Everything is built and checked in memory first (each
  picture against the manifest's SHA-256, both pages with `XmlReader`); the
  new files are written, then DCM's card last. On any fault whatever was
  written is removed, DCM's card is put back, and the battle opens exactly as
  DCM wrote it, with one line "battle briefing unavailable for this battle;
  Dynamic Campaign Mod's own battle briefing retained: ...". The postfix
  swallows every exception: one escaping would reach `CampaignUI.PlayBattle`'s
  "mission not written" and cancel the battle. A Battle AI test battle
  (`BattlePlan.TestBattle`) and a battle without a paper are left alone.
- **Clean-up.** Only files inside `battle_<id>_briefing` are written, and
  DCM's `CampaignSession.ClearBattles` deletes the whole `battles` folder when
  a campaign is loaded or started. A battle written again under the same id
  has last time's additions removed first.

`Bind` refuses any image but 1.0.4 (b816459d) and checks, before patching:
`Write`'s signature and parameter names; that `Write` still loads the
literals `battle_{0}.ini`, `battle_{0}_briefing`, `BriefingText_en.xml` and
`{StaticResource Font.Size.Header}`; that `Text` loads
`MissionBriefingLeftPane=` and `[Language_en]`; that `BriefingPaper.Body`
starts a `<Grid xmlns=`; every field read from `BattlePlan`, `Engagement`,
`BattleUnit`, `EnemyEstimate`, `GeoPoint` and `Briefing`; and the five
`BattleUnitKind` names.

Switches under `[Runtime]` (both read once at start; independent of every
other switch):

- `WorldBattleBriefing=0` installs nothing; every battle is DCM's own. On
  when the line is absent.
- `WorldBattleBriefingChart=drawn` (default) | `symbols` | `off`. `symbols`
  writes no chart page and adds the one line
  `MissionBriefingGenerateMapFromSymbols=True` after DCM's left-pane line, so
  the game draws its own symbol map (player units only). It is an opt-in for
  the case that the drawn chart does not render on a PC: the game's symbol
  reader was not traced against DCM's mission layout. `off` keeps the photo
  card only.

Log lines start "battle briefing: ": "switched off (WorldBattleBriefing=0)";
"Dynamic Campaign Mod is not loaded; nothing installed, ..."; "installed on
Dynamic Campaign Mod 1.0.4 MissionWriter.Write; ..."; "not installed:
<reason>"; per battle "battle <id> at <position>: photo <id> (<why>), chart
<tile> (<n> own groups, <n> reported enemy, x<zoom>); ..."; "the campaign is
not Global Command Operations; ..." once.

**The data** is built by `integration/world-sandbox/build_battle_briefings.py`
(run by `build_dynamic_campaign.py`, so by `tools/build_all.py`) into the
pack's top-level `gco_briefing/` folder (not `assets/`, whose pictures
CREDITS.txt lists as the carried F-35A's):

- `banners.bin`: 375 photographs at 900x320, JPEG quality 82 (20.4 MB), for
  875 of the campaign's 1,675 unit types. Selection, crop and credit are
  `build_pack`'s own (`gallery_catalogue`, `profile_pictures`,
  `briefing_photo_ok`, `banner_png`, `photo_credit`): a photo with no
  printable creator or no licence is not shipped. 16 navies have a pool of exact-class photos.
- `charts.bin`: 361 base charts at 2192x1328 and a 720x360 world locator, as
  64-colour PNG (17.5 MB), in `briefing_maps`' colours from Natural Earth
  1:10m. 245 are drawn with straight meridians between 55S and 55N; 116 are
  pole-centred (azimuthal equidistant, north up at the chart's middle) for
  the higher latitudes, where straight meridians would stretch the picture.
  Every position from 79S to 89N and 100W to 258E is at least 3 degrees of
  arc (180 nm) inside its best chart.
- `manifest.json`: unit type to photo, each photo's credit line, the pools,
  each chart's projection numbers, and the offset, length and SHA-256 of
  every picture. `GCO-BRIEFING-CREDITS.txt` lists every photo with creator,
  licence and source.

Two container files keep the upload at 4,897 files instead of 5,631.
`WorldBattleBriefingTests.cs` calls DCM's real `MissionWriter.Write` for
battle plans built from DCM's own types (switched off, another campaign, GCO,
its Northern Flank, the original draft, no photo, pool, seven faults, the ends of the campaign box, both chart
options) and compares with DCM's own output byte for byte;
`tools/tests/test_battle_briefings.py` holds the credit rule, the chart
coverage and the projection on the built files.

Only a PC run can show: that the launch briefing appears for a DCM battle at
all; that the game takes the sibling-folder branch for DCM's battles folder
(no `_info.ini` with `[Bundle]` above it); that the JPEG photo and the
indexed-colour PNG chart load; that the wrapped card and the Canvas overlay
render as intended (pane width, fonts, clipping); and that Restart from the
debrief shows them again.

## World weather theatre (`runtime/WorldClimate.cs`, `runtime/ClimateSidecar.cs`)

DCM (1.0.4 and 1.0.5 have identical weather code) has two `WeatherTheatre`s,
`pacific` (15 regions, basins `wpac` and `south`) and `atlantic` (16 regions,
basin `atlantic`), chosen by `WeatherTheatre.Of(CampaignDefinition)` from
campaign.json's `weather` or the bounds' centre longitude. GCO (-100..258,
centre 79E) gets `pacific`, so outside 75E-135W only the theatre's flat
`Fallback` applied (ClimateField adds it at weight 0.02 where no region
reaches) and no Indian Ocean or East Pacific cyclones formed. campaign.json
cannot name another theatre (`CampaignDefinition` validation rejects any
`weather` but the two ids), so the choice is a sidecar.

A campaign folder that holds `sest-climate.json` (written beside GCO's
campaign.json by `integration/world-sandbox/world_climate.py`, which also
documents every field and source) gets, from one postfix on
`WeatherTheatre.Of`, a `WeatherTheatre` built once per file, file time and
frame: DCM's Pacific and Atlantic regions by reference (copies 360 degrees
apart, new `ClimateRegion`s sharing DCM's month arrays, where a region
reaches the frame only across its edge), the file's 45 regions (Arabian Sea
and Bay of Bengal monsoons, Persian Gulf shamal, Red Sea, Arctic seas, Bering
Sea, Southern Ocean and Drake Passage, eastern Pacific, Caribbean, Gulf of
Mexico, Labrador Sea, Hudson Bay, and four seams between DCM's own regions),
DCM's three basins plus `nio`, `swio` and `epac` (new `TropicalBasin`s, boxes
moved into the frame and clipped, never copied), DCM's and the file's land
boxes, the file's steering (ridge latitude and westerly strength by month)
and fallback. Frame: `GeoBounds.Continuous` maps longitudes to within 180
degrees of the bounds' centre; copies reach 30 degrees past it, because
`DaySystems` seeds lows over bounds +-15 degrees. DCM's model cache keys on
the theatre Id (`sest-world`), so the world theatre gets its own model and
seed; everything downstream (lows, gales, cyclone seasons, battle
[Environment], deck and route rules, weather layer, storm list) is DCM's code.
WorldStorms (postfix on `For`) and LocalWeatherView work on top unchanged.

`WorldClimate=0` under `[Runtime]` turns it off (on when absent);
`WorldClimateDiagnostics=1` logs every bound member. Runs on a listed or
fitting DCM image (`DcmFit`); any member mismatch, any fault building a theatre stops the
feature with one line (later `Of` calls return DCM's theatre); a rejected
file is logged once ("world climate: ... not used (reason)") and its campaign
keeps DCM's theatre. Log line per campaign file: "world climate: <file> gives
the campaign the "World weather" theatre (sest-world): 31 Dynamic Campaign Mod
and 45 SEST climate regions (21 copies across the frame's edge), 6 cyclone
basins (wpac, south, atlantic, nio, swio, epac), 48 land boxes; frame
-101..259".

Verify group `world-climate` (`tests/WorldClimateTests.cs`): the shipped file
and the 47 edge cases of `tools/tests/sest_climate_cases.json` (the builder's
`check()` must agree, `tools/tests/test_world_climate.py`), every binding,
DCM's own theatres unchanged by fingerprint, GCO through `CampaignDefinition.Load`
and `WeatherModel.For`, the dominant region at 23 places (copies across 101W
and the date line included), monsoon, Drake and Arctic normals, DCM's sampled
July monsoon against the Pacific theatre's flat default, four seasons of
storms in each basin born inside the frame, campaigns without the file or with
a broken one, another frame, and the cost of a snapshot (about the same as
DCM's Pacific theatre) and a 2-degree map grid (about 1.5 times). Then GCO's
regional cuts, Northern Flank and Northern Sea Route: each carries the same
regions under a theatre id and name of its own (`sest-world-northern-flank`,
`sest-world-northern-sea-route`), so it gets its own theatre rather than
sharing GCO's, and its waters fall in the Kara, Laptev and East Siberian,
Chukchi and Bering regions (Celtic Sea for Northern Flank's south edge).

Data kind: climatological monthly normals, set by hand from public marine
climatology (NGA Pilot Charts, the US Navy Marine Climatic Atlas, IBTrACS,
RSMC climatologies), in the scale of DCM's own regions; not computed from a
dataset. 1.1: derive the same fields with a reproducible tool from reanalysis
the owner downloads, historical cyclone seasons (IBTrACS replay) and an
optional offline cached forecast import (labelled by kind, never fetched by
the game).

## Placed storms in the world campaign (`runtime/WorldStorms.cs`, `runtime/StormSidecar.cs`)

A campaign folder that holds `sest-weather.json` beside its `campaign.json`
(found through `CampaignDefinition.FilePath`) gets that file's storms inside
Dynamic Campaign Mod 1.0.4's own `WeatherModel` (hash-locked to b816459d).
Each storm (id, name, kind word Cyclone/Typhoon/Hurricane/Storm, waypoints
with UTC time, lat, lon, wind kn, radius nm) becomes a DCM `WeatherSystem`:
Kind Tropical with a `TropicalBasin` whose Word is the kind (so the card reads
"Cyclone (category n)" and the label "Cyclone NAME"), or Kind Gale for Storm,
with a 6-hourly `TrackPoint[]` interpolated from the waypoints (ceil(life/6)+1
points, U/V motion, Dp and Outer/R as DCM's NewTropical/NewExtratropical set
them). Longitude is continuous along the storm: the first waypoint in DCM's
`GeoBounds.Continuous` frame, each later one unwrapped from the one before
the short way, and no re-wrap, so a storm that crosses the bounds' seam (101W
for the world campaign's -100 to 258) runs past the bounds (-98, -101, -104)
and DCM's linear `WeatherSystem.At` between track points moves it a few
degrees, not round the globe; `tools/make_sest_weather.py` interpolates the
same way. Limit: Build's bins have no wrap, so past the seam the storm's wind
and sea reach only the bins at that edge of the bounds, not points beyond the
seam (which `Continuous` puts at the far end), and DCM may stop listing it
once it is 5 degrees outside the bounds; `make_sest_weather.py --check FILE
--campaign campaign.json` warns about such a storm. The weather layer, storm list (past track, forecast points and cone),
hover, contact screen, `battle_{id}.ini` [Environment] and DCM's route and
deck rules therefore see one storm. A campaign without the file is unchanged.

Two postfixes, installed by a lazy bind of its own (now, when DCM's assembly
loads, or from a 2 s `GameMain.Update` poll), independent of
`CumulativeCombatCosts` and World Operations:
- `WeatherModel.For(CampaignDefinition, int)` reads the definition's sidecar
  once and ties its storms to the returned model instance. When a model's
  storms change (its first tie, or a campaign without a sidecar reusing a
  model with the same theatre, seed and bounds) its `_snapshots`,
  `_snapshotOrder` and `_grids` are cleared under its `_lock`. The tie is on
  the instance, so `WeatherEffects._model` (cached for the sim's life) and a
  sim that samples weather before `CampaignSession.Prepare` get the storms
  with no field reset.
- `WeatherModel.Build(DateTime)` (private) appends each storm alive at that
  time (Born <= utc <= Dies, Build's own test) to the new snapshot's
  `Actives` and to its `Bins` with Build's asymmetric clamping
  (`StormSidecar.BinRange`, checked against every native system's bins).
  The snapshot is unpublished while the postfix runs.
- `WeatherModel.SnapshotAt(DateTime)` and `Grid(GeoBounds, double, DateTime)`:
  DCM builds outside its `_lock` and stores afterwards, so a build that began
  under the old storm set could be cached after a re-tie cleared the model.
  Each tie has a generation (bumped under the gate on every change and on
  Stop); a prefix notes it and a postfix drops the snapshot or grid just
  stored when it changed meanwhile, so the next query rebuilds that hour.

`Stop` (any reflection or injection failure) bumps every tied model's
generation and clears its caches (weak references to the tied models are kept
for this), so no cached hour keeps a placed storm and DCM's own weather is
really what remains. A sidecar that cannot be read (locked, no access, a bad
path) skips that campaign only, with one "world storms: <path> unreadable
(...)" line; the failure is remembered for 30 s (`RetrySeconds`), so the
`For` calls DCM and the battle views make every few seconds neither read the
file nor log again, and the first `For` after that reads it again (logging
only a changed failure or file time). The file is read outside the feature's
lock. It no longer stops the feature. `rmw` is all or nothing per storm (every waypoint or none), in the
runtime reader and in `tools/make_sest_weather.py` alike.

Fixed-weather zones are not in this version: `Compose` returns the
`WeatherSample` struct by value, so a postfix cannot change it.
`WorldStorms=0` under `[Runtime]` keeps DCM's weather exactly as it is (on
when the line is absent). `WorldStormsDiagnostics=1` (default off) logs every
member bound, the sidecar path, each injected storm once per campaign hour,
and, from a postfix on `Battles.WeatherOf`, each contact's battle
[Environment]. Any mismatch logs one "world storms unavailable; Dynamic
Campaign Mod's own weather retained" line. The sidecar is written and checked
by `tools/make_sest_weather.py`; the Hormuz test campaign carries Cyclone
DARYA (`integration/test-campaigns`).

Verify groups `world-placed-storms` (`tests/WorldStormsTests.cs`: bindings,
the committed Hormuz sidecar through the runtime's reader, Build bins, storm
list, At/Battle in and 500 nm outside the storm, model scoping, the
stale-cache guard, an unreadable sidecar, Stop clearing tied models, the map
layer below, fail closed) and `storm-sidecar-builder`
(`tools/tests/test_make_sest_weather.py`). Both run every edge case in
`tools/tests/sest_weather_cases.json` (BOMs, repeated keys, NaN, nesting,
id/utc forms, limits, partial rmw): the runtime through `File.ReadAllText` and
`StormSidecar.Parse`, the builder through `make_sest_weather.check_bytes`, and
each must reach the file's verdict, so `--check` and the game agree. The
fixture (`make_test_campaigns.py`, the Hormuz `sest-weather.json`) is in the
build receipt's source hashes.

### Weather layer on the tactical map (`runtime/WorldStormsMap.cs`, `runtime/StormMapGeometry.cs`)

In a Dynamic Campaign Mod battle the tactical map's **Layers** menu has a
**Weather (storms, gale rings, forecast track)** entry (added once per game
session, on). With it on, every storm of the campaign's weather model is drawn
at the battle time (`BattleSession.Plan.Engagement.At` plus
`GameTime.missionElapsedTime`): placed storms and DCM's own tropical cyclones
and gales alike (Highs and weak Lows are left out), each with a centre marker
and DCM's label and wind ("Cyclone DARYA 65 kn", "gale 150 nm, core 21 nm"),
the gale-force ring (DCM's `GaleRadiusNm`, coloured by wind: gale yellow,
storm orange, hurricane force red, 96 kn+ magenta), the dashed core ring
(`TrackPoint.R`) and the dashed track ahead to +1, +3, +6 and +12 h (while the
storm lives) with time labels. It follows the battle clock and the map's pan
and zoom. Hovering the map inside a storm shows a readout: label and wind,
distance from the centre, inside or outside the gale ring, and the motion
("moving NW 14 kn"). Storms more than 1500 nm from the battle, now and at
every forecast point, are not drawn.

How, as R.A.T.S. Topographic Map 1.7.0 does it on Sea Power 0.9.3: the menu
entry is a `SeapowerUI.MapLayer` built with its internal
`.ctor(MapDisplayState, in GizmoLayerManager.Entry, bool)` and added to
`MapDisplayState.Tactical`'s `Layers`, `LayersByName` and `LayersById`
(name `SEST_WEATHER`, number 610 or the next free one; its text is set in the
language dictionary under `maplayerssest_weather`). A postfix on
`MapControl.RenderedLayer.OnRender` notes the rendering `MapBase`
(`MapPanel.ParentMap`) whose `DataContext` is the tactical view model
(`Globals._mainGameViewModel.Map.DisplayMap`); the drawing is a Noesis
`Canvas` inserted after the map in its parent `Panel` (as Topographic Map's
legend), redrawn from a `GameMain.Update` postfix only when the storms change
(every 2 s real time or 30 s of battle time) or the map moves. Geo goes to view
through `MapBase.TryLocationToView` (the map's own projection), view to canvas
through `UIElement.TranslatePoint`, and the hover through
`TryViewToGeoPosition`. Storm positions are DCM's own `WeatherSystem.At` at the
exact time, from the snapshot of the whole battle hour (one snapshot per
hour, so DCM's 24-entry cache is not churned). The model is
`WeatherModel.For(CampaignSession.Sim.State)`, else the model `For` returned
last.

`WorldStormsMapLayer=0` under `[Runtime]` leaves the layer out (on when the
line is absent; it needs `WorldStorms=1`). Every member is bound by
reflection first; a mismatch or any later failure logs one "world storms map
layer unavailable" / "world storms map layer stopped; the placed storms
themselves are unchanged" line and only the layer stops. Lines: "world storms
map layer installed: ..." once per launch; "world storms map: layer
"Weather ..." added to the tactical map's Layers menu (#610), on" at the
first battle; with `WorldStormsDiagnostics=1` also "world storms map bind:
...", "world storms map: drawing on the tactical map (host <Panel type>)",
"world storms map: weather model from the running campaign", and every 10 s
"world storms map: <n> redraw(s) in 10 s (...); battle <UTC> at <lat lon>;
<k> storm(s): <id> <lat lon> <kn> kn <nm> nm off, gale <nm> nm". Not proven
off the PC: that the tactical `MapBase`'s `DataContext` is the
`MapViewModel` (if not, the diagnostics line "a rendered map with view model
<type> is not the tactical map" names it), that the map's parent panel shows
the canvas over the map, and that `CampaignSession.Sim` is still set during a
battle (the fallback model covers it). The managed test proves the
geometry, the collected storms against DCM's own track, and every game and
DCM member binding against Seapower-Scripts ea653e49 (Build 261123). The optional sea-state
shading grid is not in this version.

### Local battle weather (`runtime/LocalWeatherView.cs`, `runtime/LocalWeatherPolicy.cs`)

In every Dynamic Campaign Mod battle (Global Command Operations included,
with or without placed storms), what the player sees follows where they
look and changes with the battle's time as DCM's own weather systems (its
tropical cyclones, gale-force lows and fronts, plus any placed storms) move:
a storm arrives and passes. `LocalWeatherAllBattles=0` limits it to
campaigns with placed storms (`sest-weather.json`), as the first slice did; a
view started on placed storms still ends, baseline restored, when they go.
Only when the battle's written weather is the model's own: at the battle
start `BattlePlan.TestBattle` must be false (DCM's Battle AI tests,
`TestBattles.Build`, fix their weather at scattered cloud, sea state 2,
8 kn and no rain/fog/snow/thunder) and `BattlePlan.Weather` must equal
`WeatherModel.Battle(Engagement.Point, Engagement.At)` in every field
(SeaState, WindFrom, WindKnots, Clouds, Rain, Snow, Fog, Thunderstorm,
Typhoon, Storm); otherwise the battle keeps its own weather and one line says
why ("battle <id>: a Dynamic Campaign Mod Battle AI test battle
(BattlePlan.TestBattle) ..." or "... its written weather is not the campaign
model's own at the Engagement point and time (SeaState 2 written, 9 model;
...)").
Every 2 s real time (a `GameMain.Update` postfix, main thread) the view point
is the unit the camera is attached to (`RenderPosition.IsCameraAttachedToTarget`
and `getSelectedObject().getGeoPosition()`), else the free camera's focus
(`RenderPosition.getUnityPosition()` through `Utils.worldPositionFromUnityToLongLat`
with `Globals._currentCenterTile`, as `RenderPosition.OnUpdate` converts it);
`LocalWeatherFollow=centre` samples the battle centre instead (default
`view`). An aircraft view (the attached unit's `ObjectBase.IsAirUnit`,
Aircraft or Helicopter, or any attached unit above 100 m such as a missile,
at `getHeightInMeters()`) samples the weather under
the aircraft; with `LocalWeatherAircraft=1` (default) the sea state is held
above `LocalWeatherAirSeaMaxM` (default 1500 m) and fog above the cloud
layer's end height (`CloudsManager.getCloudParameters()._cloudLayerBlendEndHeight`
x 67.2000656 m, as `WingVapor` converts it; 300 m when unknown); wind, rain,
thunder and snow follow (the game itself fades rain and snow by the camera's
height against that layer and judges visual ranges against it).
That point is sampled from the campaign's DCM model,
`WeatherModel.For(CampaignSession.Sim.State).Battle(point, utc)` (the
`At(...).ToBattle()` the battle's `[Environment]` was written from; the model
`For` returned last as the fallback), at the battle time
(`Engagement.At + GameTime.missionElapsedTime`) in 10-minute steps counted
from the exact `Engagement.At` (DCM caches 24 snapshots keyed by the second;
step 0 is the very time `Battles.WeatherOf` wrote the `[Environment]` for, so
at the battle centre at the start the view samples the written weather). Inside a battle the game's lat/lon
and DCM's are the same numbers: `MissionWriter.Point` writes
`(lon - centre) * 60, (lat - centre) * 60` nm and the game reads that back at
60 nm per degree on both axes (`RelativeNMToGeo` 27.5594959 units per nm,
`GeoPosFromRelativeOffset` 1653.5697936 units per degree).

The sample reaches the game's one global weather through the setters
`Trigger.TryActionTrigger` uses, in its order, with hysteresis
(`LocalWeatherHysteresis`): a change waits until the target has asked for it
5 s without a break; the sea state changes by `Environment.setSeaState`
straight to the sampled whole value (one new Ceto spectrum condition, never a
ramp) at most once per 25 s; the wind (`CloudsManager.set_CurrentWindDirection`,
then `DynamicSky.ForceUpdate`) at most once per 25 s; rain, thunder
(`IsLightning`), snow and fog at most once per 20 s each, and none of them
while the battle's clouds are "clear" (the game skips `Weather=` then).
Clouds are held at the battle's own value unless `LocalWeatherClouds=1`
(default 0): then they follow DCM's `BattleWeather.Clouds` one cover step at
a time (`Clear Scattered Scattered_1 Scattered_2 Broken Broken_2 Broken_3
Overcast`, never to or from Clear, which gates the flags), after 15 s and at
most once per 120 s, through `Environment.changeCloudsCoverage(name)`, the
call a trigger's Set Clouds makes (it writes `Session._missionClouds`,
redraws every cloud and updates the sky); a save writes the baseline cover
with the plain `Environment.setCloudsCoverage`, and a trigger's Set Clouds
(`_setClouds`) becomes the baseline cover. The flags are judged under the
cover the game holds at each tick. The baseline is the game's weather when the battle's view layer
starts (the mission's `[Environment]`). A mission trigger's Set Weather
becomes the new baseline for each channel it sets: a postfix on
`Trigger.TryActionTrigger` (true only after its actions ran) adopts every
channel whose `_setSeaState`/`_setWindDirection`/`_setRain`/`_setThunderstorm`/`_setSnow`/`_setFog`
tuple has `Item1` set, whatever the value (so a trigger that sets the value
the view already applied is still kept); any other outside change is adopted
by comparing what the game holds with what SEST last applied, at every tick
and again at the start of every save and of the restore (so a trigger in the
2 s before a save is in that save). A prefix on
`SaveLoadManager.WriteMissionToFile` (SaveGame's only writer) puts the
baseline into the fields with the plain setters (no Ceto, no sky update)
when what the game holds is not the baseline, and a finalizer puts the view
weather back, so every save holds the battle's own weather. When the battle
ends, its scene is replaced, the campaign's weather model or (for a view
started on them) its placed storms go, or the feature
stops, the baseline is restored visibly: every channel the game holds (read
back from `Environment`/`CloudsManager`, not a cached copy) away from the
baseline is put back, every channel when the game cannot be read. If the
game's setters throw partway through a change, what the game then holds is
read back as the applied weather (not taken for a trigger), so the stop that
follows still restores every half-applied channel. With `LocalWeatherAllBattles=0`, campaigns without placed storms are left alone. The game holds ONE
weather: everything that reads it (sensors, ship motion, flight decks, and
Dynamic Campaign Mod's battle AI through `BattleSession.ReadEnvironment`) sees
the view's weather; DCM's AI is not changed in this slice.

`LocalWeatherView=0` under `[Runtime]` leaves it out (on when the line is
absent; it needs `WorldStorms=1` and is installed with the storms, before the
`CumulativeCombatCosts` return in `RuntimeFixesMod`). Its other switches,
all under `[Runtime]`: `LocalWeatherAllBattles` (1), `LocalWeatherAircraft`
(1), `LocalWeatherAirSeaMaxM` (1500, 0..20000), `LocalWeatherClouds` (0),
`LocalWeatherFollow` (`view` or `centre`); a bad value takes the default and
logs one "world storms local weather: [Runtime] <key>=<value> (... used)" line. Lines (all start "world
storms local weather", so the test-campaign collector keeps them): "...
installed: ..." once per launch; per battle "battle <id> at <lat lon> <UTC>
(Cyclone DARYA, model from ...): view weather on; baseline SS3 dry wind SE,
clouds held at <value>" (GCO: "(Dynamic Campaign Mod's own weather, no
placed storms, model from ...): view weather on, following the view; ..."),
or with `LocalWeatherAllBattles=0` "... the campaign has no placed storms ...",
or "... no Dynamic Campaign Mod weather model ...", or
the Battle AI test / written-weather line above; "Sea, Rain set by a mission
trigger; baseline now ..." (or "... changed outside (a mission trigger?) ...");
every change "applied sea state 3 -> 9 (setSeaState), wind SE -> S, rain on,
thunder on at view unit <uid and name> <lat lon> (<e> nm E, <n> nm N of the
battle centre); now ...; held ..."; "save: the battle's own weather written
(...), not the view's (...)"; "battle <id> (the battle ended): baseline
restored ..."; with `WorldStormsDiagnostics=1` also every member's bind line
and every 10 s "view <unit|camera> <lat lon> ..., battle <UTC> (sampled
<hh:mm>Z): DCM SeaState=... WindFrom=... <kn> kn Weather=... Clouds=...
storm Cyclone DARYA; target ...; applied ...; baseline ...; held ...". A
mismatch or failure logs one "world storms local weather unavailable/stopped;
the battle keeps its own weather" line, restores the baseline and stops only
this feature.

Proven off the PC (`tests/LocalWeatherTests.cs`, verify.py
`local-battle-weather`): the hysteresis and the pure baseline save/restore
controller, including an Apply that throws partway (the save and the restore
still put the baseline back), a trigger just before a save or the end, and a
trigger that sets the value already applied; that `Trigger.TryActionTrigger`
returns true only after its Set Weather actions ran and reads the six tuples
the postfix reads; the own-weather gate on DCM 1.0.4's real `BattlePlan` and
model (a plan written from the model passes after 30 other samples; a
`TestBattle` plan and a plan with the AI test's calm weather do not);
the battle-frame constants in the game's and DCM's IL; every game and DCM
member bound against Seapower-Scripts ea653e49 (Build 261123) and DCM 1.0.4; and DCM 1.0.4's
own model with DARYA placed, sampled through `LocalWeatherView.Sample` at
Groups D and E of the Hormuz test campaign (15 Jan 08:00Z): D sea state 9
with rain and thunder, E sea state 3 dry (seed 4242; over 60 seeds D is 7+
in 57 and E 5 or less in 45). Not proven: anything on screen (that
`setSeaState` mid-battle redraws the waves without a hitch, that the rain
and lightning follow the flags, that `ForceUpdate` after a wind change is
enough), that a mission trigger's weather reaches the baseline in play (the
`TryActionTrigger` postfix and the live save hooks run only on the PC), that
a normal DCM battle passes the own-weather gate in play (the plan's weather
and the model's must still agree at the battle start), that `CampaignSession.Sim` is set in a battle, that a reloaded
mid-battle save picks the view up again, and how DCM's battle AI behaves on
the view's weather. PC steps: `integration/test-campaigns/README-TESTS.txt`
section 1h (L1-L9).

## Sea ice in battles (`runtime/SeaIceModel.cs`, `SeaIceRules.cs`, `SeaIceBattle.cs`, `SeaIceSheet.cs`), 21 November 2026

Any battle (Dynamic Campaign Mod or not) gets seasonal sea ice for its
position and calendar date. `SeaIce=1` under `[Runtime]` (default on);
`SeaIceDiagnostics=1` (default off) logs. Every part binds by name and
signature against 0.9.3 aae79728 and fails closed with one line ("sea ice:
<part> not installed; native behaviour kept" or "... stopped for this
session; native behaviour restored").

**Battle start and date (`SeaIceWaitForMission=1`, default on).** The ice
starts only once the game has finished loading the mission
(`SceneCreator.IsLoadingDone`, set at the end of `LoadMission`) and the
Environment's clock holds a real date (its Year/Month/Day/Hour/Minutes/Seconds
fields, read directly: `Environment.DateTime` throws on an undated clock).
`LoadMission` creates the taskforces before `SetupMissionEnvironment` dates the
clock, and the campaign map has an Environment that is never dated; R15 read
both as 2029-01-01 (deep winter, 98 % at high latitudes) and drew a sheet there.
Until then every part keeps the native behaviour. Two lines, once per scene:
"sea ice: waiting: the mission has not finished loading after 60 s ..." (the
game's own loader stopped: its error is earlier in Player.log) and "sea ice:
off in this scene: the mission has loaded but the game's clock holds no valid
date ...". `SeaIceWaitForMission=0` restores the R15 reading. A missing
`[Environment] Date=` is the game's own 1970-01-01, which is used as given.

**Polar frame (`SeaIcePolarFrameLatitude=85`, 70-90).** A battle whose origin
(rounded to a whole degree) is at or poleward of this latitude anchors the
lead field, the sheet and the channels in an azimuthal-equidistant frame about
the nearer pole instead of the equirect one: at 87N the equirect frame put the
sheet's outer rings 29 % off in east-west scale, and an origin within half a
degree of the pole clamped cos(lat) to 0.05 and produced positions past 90N.
North-south is exact and east-west within 0.2 % at 85-90 degrees; the pole is
an ordinary point. Battles below the threshold are unchanged (the same leads
on the same date). The visuals report also names the camera ("camera 'Main
Camera' 210 m up, pitch 35 deg, far clip 40.0 km, 3 cameras enabled", or "NOT
rendering"), because "0 visible" counts what any camera drew last frame.

**Model.** `SeaIceModel` is a line-for-line port of the weather branch's
`mno_env/seaice.py` (`concentration`, `edge_shape`, `ice_at`,
`NORTH_EDGE_CAP` 80.5, `EDGE_X15`). The base edges come from
`SeaIceData.g.cs`, which `tools/make_sea_ice_data.py` writes by solving
`seaice.edges_on(date 12:00 UTC)` (baseline 2016_2025) for every calendar
date of a common and a leap year: 731 rows keyed by (leap, month, day), the
noon value of the date, no interpolation (the Python edges are step functions
of time). The NSIDC file holds monthly hemispheric extents only and the
regional edge shape is fitted by eye (seaice.py says so): a climatology for
game rules, not an ice chart. seaice.py on 10 March at 36E: 18.7 % at 72N,
62.3 % at 74N; 12 January at 68S 42W: 37.1 %. `tools/sea_ice_model.py` is the
same formula over the same tables for the test campaigns.

**Measured Arctic edge (SEST, 28 Nov 2026).** Against NSIDC's own monthly
edges the fitted northern shape was far off: a ring of edge and heavy pack at
80.5N (the hard cap) round the pole from August to October, and winter pack
across the southern Barents Sea, which has been open water there in
2016-2025. Two changes:
- The cap is a soft knee (`NorthEdge`: unchanged well south of 80.5N, 35 % of
  the distance past it beyond), so outside the measured sector the shape
  survives in compressed form.
- From the Greenland Sea east to the Beaufort Sea (`ArcticWeight`: full from
  15W to 135W, easing out by 25W and 125W) the 15 % edge is NSIDC's measured
  one. `tools/make_sea_ice_arctic.py` reads the 120 Sea Ice Index (G02135)
  v4.0 monthly extent polylines for 2016-2025 (NSIDC polar stereographic,
  exact meridian crossings), takes the edge of the pack that reaches the pole
  on each meridian, fills island gaps (Franz Josef Land, Severnaya Zemlya,
  the New Siberian Islands) and treats a wider gap as ice to the coast, and
  keeps the lower median of the ten years, smoothed over 4 degrees:
  `SeaIceArcticData.g.cs` and `tools/sea_ice_arctic_edge.json` (12 months x
  360 meridians). A date between two mid-months mixes them in a straight
  line. The measured line is the pack's northernmost edge, so it is used only
  from 72N (69.5N off the Murman coast, 71N in the Pechora Sea, 77N behind
  Novaya Zemlya in 59-69E, never south of 67N) or a degree south of the edge
  itself; the White Sea, the Pechora Sea's coastal ice, the Kara Sea behind
  Novaya Zemlya, the Kara gulfs, the Baltic and the Gulf of Alaska keep
  seaice.py's ice. The northern Chukchi Sea (from 70.5-72N) blends from its
  regional model into the measured edge, so the regional mask leaves no seam.
  Results: 1 October edge at about 81-82N in the Barents and Kara Seas and
  77-80N from the Laptev to the Beaufort; 10 March edge at about 76N at 36E.
  Baffin Bay, Hudson Bay and the Canadian islands are unchanged.
  Measured Antarctic edge (28 Nov 2026, GCO open to 79S): all round
  Antarctica the 15 % edge is NSIDC's measured one, built the same way by
  `tools/make_sea_ice_antarctic.py` from the 120 southern polylines (polar
  stereographic south): on each meridian the crossing furthest from the pole
  north of 50S; a meridian without one is open water to the coast (80S, no
  ice), except gaps of up to 12 degrees between meridians with ice and the
  Antarctic Peninsula's meridians (70W to 54W), which are interpolated (the
  ray met land first). `SeaIceAntarcticData.g.cs` and
  `tools/sea_ice_antarctic_edge.json`; `SeaIceModel.AntarcticEdge` replaces
  the hand-fitted southern ring outright. Results: September edge at about
  55S south of Africa and 59S in the Weddell Sea; February open water off
  Dronning Maud Land while the western Weddell keeps its pack. The Polar
  South test campaign's S2, S4 and Red S2 moved onto the measured January
  ice (65.4S 45W 51 %, 66.2S 45W 69 %, 62.5S 38W 1 %). The weather branch's exact path (hard cap, no measured edge) is
  `ConcentrationWeatherBranch` / `concentration(..., hard_cap=True)`, used
  only for the golden comparison with seaice.py and the startup table check.
  The source polylines are not in the repository; `make_sea_ice_arctic.py
  --src <zip> --check` rebuilds the table from them and compares. Ice
shelves and icebergs are not in this slice. Concentration is looked up per
0.05-degree tile and date (`SeaIceTileCache`), never per unit:
`getFloeIce(GeoPosition)` has no unit and runs for the selected object every
frame, for sensor windows and for torpedo seekers.

**Sonar noise.** Postfix on `Environment.getFloeIce(GeoPosition)` (its only
caller is `getOceanNoise`, which every sonar and seeker calls at its own
position). The native value, the blue channel of a static seasonless
texture, is replaced by the model's: 98 % maps to the native map's largest
ice value (blue / 10, read once from `_environmentMap`), 0 % adds nothing.
`SeaIceNoiseMax=<dB>` overrides the scale. `SeaIceNoise=0` keeps the native value.

**Ships.** Postfix on `Compartments.UpdateWantedVelocityInKnots` (called by
`Vessel/Submarine.OnFixedUpdate` before `applyMainThrust`, which reads the
result). The wanted speed is capped at factor x the hull's top telegraph
speed (the max of `_telegraphVelocities`, the table the method itself uses
surfaced): ice.py's access table, open 1.0 / caution 0.7 / restricted 0.4 /
blocked 0, thresholds by class (none 10/30/60, ice_strengthened 30/60/80,
polar_class 60/90/101, icebreaker 90/101/101). Classes come only from
ice-capability.json's `units`, which is empty on purpose, so every ship is
"none" today. 1 pp of hysteresis. No hull is ever trapped (review: the
state and a 0.5 nm direction-of-travel sample both came from the 0.05-degree
tile cache, so they were equal and a blocked ship was dead in the water for
good): when blocked, astern is always allowed at 0.4 x flank; ahead gets 0.4
when the lightest of the unquantised model (`SeaIceModel.Concentration`, not
the tile cache) 1, 3 and 6 nm along the heading is equal or lighter (within
0.05 pp) than the model at the hull, and otherwise 0.1 x flank, steerage way,
so the rudder can still turn it toward open water (a chosen minimum: the hull
creeps into heavier ice only while its master keeps it pointed there).
Submerged boats are not capped. The player's ship gets "Held by pack ice (NN
%): heavier ice ahead, steerage way only" / "In ice ... speed limited to N
kn" (`MainGameViewModel.RaiseAlert`), at most every 30 s.
`SeaIceShips=0` turns it off.

**Submarines.** Heavy ice is 60 % (ice.py's "blocked" for class none;
`SeaIceSubHeavyPercent`), the keel clearance 30 m (0.446 Unity units at the
game's 220.472656 ft per unit; `SeaIceKeelMeters`), a design constant. A
DesiredAltitude clamp alone was not enough (adversarial review): the depth
branch of `Submarine.OnFixedUpdate` runs only while diving or with
DesiredAltitude < -0.01, and `applyDepth` writes `_targetAltitude = 0` in its
surfacing branches. So: a prefix on `Submarine.OnFixedUpdate` holds a
submerged boat's DesiredAltitude at or below -keel before any of its depth
code runs (OnFixedUpdate reads DesiredAltitude, then DepthKeeping copies it
into `_targetAltitude`, then `applyDepth`; the surfacing branches need the
target and the boat within `_bowUnderWater - _trimDepth` of the surface, so
they are never reached), retracts raised masts and the snorkel; a prefix on
`setDepth(float)` clamps every shallower order (Surface, periscope depth,
presets, AI, the EmergencySurface state's `setDepth(0)`); a postfix on
`needToEmergencySurface` refuses the blow and resets
`WasEmergencySurfacingInitiated` (design choice: a flooding boat under the
pack must reach a lead; `SeaIceBlockEmergencyBlow=0` allows the blow, which
the depth clamp still holds below the keel); prefixes on
`SensorSystem.Enable(bool, bool)` (every periscope, ESM, radar mast raise
path) and `SnorkelMastSystem.Enable(bool)` refuse raising; `Disable` is never
touched, so lowering always works. Three more holes closed (review):
- manual depth control: the pitch and ballast keys
  (`InputHandler.handleVesselInputs`, keys 0xa4-0xa7) set
  `_playerHeightControl`, and `applyDepth` then ignores the target depth and
  rises on the player's ballast rate. Held, the OnFixedUpdate prefix calls
  the public `ObjectBase.setPlayerHeightControl(false)` before `applyDepth`
  runs, the `setDepth(TargetPitch * 1000)` that `changePitch` ends with is
  dropped, and a postfix on `applyDepth` keeps the boat at or below its
  ceiling (the deeper of its depth when the hold began and the keel; it only
  ratchets down), zeroes upward ballast rates there and undoes the surfacing
  branch. The player gets one "Manual depth control overridden" message per
  hold;
- shallow water: a postfix on `Submarine.DepthKeeping` clamps its own
  `_targetAltitude` (raised for bottom clearance, or 0 = surface when that
  is above periscope depth, for player boats) to the keel, or to the boat's
  current depth when the bottom forbids the keel;
- AI snorkelling: `SubmarineStates.Snorkelling.onFixedUpdate` raises the
  snorkel once at depth and latches `_depthReached`, and its only exit is a
  full battery. A prefix (injecting `_submarine`, `_depthReached`) keeps the
  state from trying while held and clears the latch once on release; the
  order the clamp replaced (setDepth and DesiredAltitude) is remembered and
  given back on release unless a new one was given, so the boat goes to its
  periscope depth in open water, snorkels and leaves the state as the game
  intends. A player boat's order comes back the same way.
Leads: the deterministic lead field
(`SeaIceField`, two octaves of value noise thresholded at the concentration's
quantile, seeded by the battle's first date) that the sheet draws; a boat
whose footprint (centre and 45 m fore, aft and abeam) is open water there is
free. Messages: "Ice overhead (NN %): cannot surface ... Holding below 98 ft
until open water or a lead", "Order refused", "Emergency blow impossible
under the ice", "Mast stays down" (at most every 20 s per boat).
`SeaIceSubmarines=0` turns it off.

**One ice edge.** `IceEdge` (SeaIceRules.cs) is the single threshold for
everything the ice does or shows: the sheet and its floes, the ship speed
cap, the submarine hold, channels, bow pieces, breaking sounds and noise, the
ice term in the ocean noise, and the campaign map's fill, cyan edge line,
readout and group speed. Under it nothing is drawn and nothing acts; at or
over it the ice is drawn and acts, so whatever slows a ship is on screen.
`SeaIceEdgePercent` (default 10, accepted 5-30; InvariantCulture; anything
else is the default with one log line) moves all of them together. 10 is
the first ice.py threshold of class none, so the stock speed bands are
unchanged and the sheet and map now start where the slowing does (the
23 Nov preview: slowed at Bear Island in 13 % ice under a 15 % sheet edge);
`SeaIceEdgePercent=15` gives the NSIDC extent line for the picture AND
lifts the class-none caution band to 15 %. A `SeaIceSubHeavyPercent` under
the edge is raised to it (one log line). One line, the first time SeaIce or
CampaignIce reads it: "ice edge 10 % (default): ice is drawn, slows ships,
holds submarines and shows on the campaign map from here".

**Hull contact (`SeaIceContact=1`, default on).** The rules above apply where
a hull meets the ice the player sees, not wherever the area's mean
concentration is over a threshold (owner, MNO Ice 02: a frigate at 13 % ice,
under the sheet's 15 % edge, so with no ice drawn, was capped at 0.7 x flank
the whole way, `speed caps` 550-585 per 10 s). Five times a second of game
time, 21 points over each hull (7 stations from `SeaIceContactNearM`
(default 10 m, 0-50) abaft the stern to as far ahead of the stem, on the
centreline and as far outside either side; length and beam from the unit's
`_dimensions`, its true heading) are tested against the drawn ice
(`IceSurface`): with the sheet, the field the near (1 km) chunks contour
(`IceMesher.Lattice`, `LatticePercent`, `FloeRegime` and `NodeInside`, the
functions `IceMesher.Build` itself uses, one 25-point lattice and its regime
cached per chunk: the separate floes of `SeaIceFloes` where the chunk holds
drift ice, the pack field above; SeaIceTests proves it equal to the mesher at
every grid point, through the floe/pack blend), with the carved channels cut
as the near chunks cut them (a point in a channel, `IceCarveSnapshot.OpennessAt`
over 0, or on a small floe pushed out of one, is open water; a ship's own
fresh track neither opens nor pushes anything for that ship, as for the
channel easing); with
`SeaIceSheetMode=floes` or the fallback, the placed floes
(`FloePlacement.Covers`, the same slots and rectangles) below the heavy-ice
percent only: from `SeaIceSubHeavyPercent` up, and for submarines always, the
sheet's field decides, so the sparse fallback cubes never open the pack.
Stations weigh 0.5
at the stern to 1.5 at the bow. The weighted share on ice over
`SeaIceContactFullShare` (default 0.35, 0.05-1), at most 1, is the hull's
gain; it rises at once and falls with a 1.5 s game-time constant (0 below
0.05, so the grinding loop stops about 4.5 s after the hull clears a floe).
The speed rule's ice here, the lightest ice ahead and the reference are all
multiplied by the gain after the channel easing (`IceCarve.CapInContact`), so
the escape test still compares like with like, and the breaking intensity
(bow pieces, grinding sound, breaking noise) is multiplied by it too: contact
only ever eases the area rule, never hardens it, and in the heavy pack (gain
1) nothing changes. A submerged boat under heavy ice (unchanged 60 %) is held
unless every point of its own footprint is clear (replacing the 45 m cross).
The fallback cubes are not cut by channels (they are not drawn cut either).
If the floe calibration fails (floes off), the contact field is rebuilt on
the pack field with the chunks. Any exception turns contact off with one line and every
rule goes back to the area concentration; an install self-check does the
same. Under `SeaIceDiagnostics=1`: "sea ice contact: <unit> meets ice: N/21
points, share, gain" and "clear of the ice" on each change, and every 10 s
"sea ice contact, last 10 s: surface hull samples on ice N, clear of it M".
`SeaIceContact=0` restores the area rule exactly.

**Visible ice.** `SeaIceSheet` (a `DontDestroyOnLoad` driver): a continuous
sheet wherever the concentration reaches the ice edge (10 %, `SeaIceEdgePercent`), with
leads from the same field, so its edge is the modelled ice edge and above
about 80 % it reads solid. 156 chunks in three nested levels (1 km chunks over
8 km, 4 km to 32 km, 16 km to 96 km; 32 x 32 marching-squares cells, so about
31 m / 125 m / 500 m), built on the thread pool (`IceMesher`, pure arrays);
every chunk is a closed slab (see "Ice visuals and ship effects" below) seen
from above and from periscope and underwater views. Refill (review: 6 builds per 0.5 s layout tick meant about
13 s of open water after every date change, camera jump or battle start):
builds are queued nearest first whenever a slot frees (up to 2 x cores,
6-32), the layout reruns at once after a 1 km camera jump, uploads run to a
per-frame time budget (2 ms, 3 ms while more than 8 chunks are missing; at
least one per frame), and the sheet is double buffered: a chunk the camera
left, and every chunk at a date change, stays drawn 0.15 m lower until every
chunk over its area is ready (at most 10 s). When the battle ends (no
Environment) every pooled chunk object and its mesh, and every floe, is
destroyed. Placed through the game's own
`Utils.longLatToLocalV3(geo, Globals._currentCenterTile)` and the battle's
geo frame, so it stays put when the game recentres its floating origin
(inverse: `Utils.worldPositionFromUnityToLongLat`, not `RelNMFromGeoPos`).
The material is matt (below); no image file. Height
(`IceSheetRule`; review: the old lift of half Hs put the underside above the
sea from sea state 6 and buried ships 3-7 m): each chunk rides the mean of
five Ceto samples over it (sea level 0 without Ceto; rises smoothed, falls
immediate) plus half the WMO significant wave height of the battle's sea
state, capped at draft - 1 m = 1 m so the underside is always at least 1 m
below the sea surface and below the lowest sample; `SeaIceSheetLiftM`
overrides inside the same cap. Near a surface unit (ships and surfaced boats,
marked by the speed postfix once a second, within 0.3 km of the chunk) the
top is held at or below the unit's waterline (its Unity y). No collider (it would also stop torpedoes, shells and sensor
rays; ships are held by the speed cap). If the sheet cannot be built, or
with `SeaIceSheetMode=floes`, small flat floes (Unity cubes, default material,
`SeaIceFloeCount` up to 300) within 3 km ride Ceto's waves
(`Ceto.Ocean.Instance.QueryWaves`, by reflection with a closed delegate
rebound per ocean); re-placed every second and at once when
`Globals._currentCenterTile` changes, each keeping its wave height (no snap
to y = 0). `SeaIceSheet=0` draws nothing.

**Drift ice as separate floes (`SeaIceFloes`, `SeaIceFloeField=1`, default
on), 24 November 2026.** Owner's PC look at MNO Ice 01 (Barents, about 51 %):
the pack field drew a few large solid sheets (over 4 km2 at 51 % one connected
piece held 69 % of the ice, median piece 135 m) and a ship's channel made them
vanish in large chunks. Below `SeaIceFloeFullPercent` (default 44) the ice is
now a field of separate floes; from `SeaIceFloePackPercent` (default 60, never
above `SeaIceSubHeavyPercent`, so the submarine rule reads exactly the old
pack field) it is the pack field as before; between, the two blend
(smoothstep). Floes sit on three world-anchored grids (360 m, 150 m, 64 m
cells, one candidate floe per cell, centre jittered), each a 7-sided convex
polygon (one of 32 fixed shapes, turned, stretched up to 1.6 : 1) with a
hashed threshold: a floe appears when the concentration passes its threshold
and grows with it, so sparse ice is small floes far apart and close ice larger
floes in contact; floe counts fall about as D^-2 with size (at 35 %: about
1,800 floes per 16 km2, median 35 m across, the largest piece 2 % of the
ice). The ice share is calibrated once (the pack field's quantile method,
65,536 samples, about 0.4 s on the thread pool at install, after the table check), so the share is
still the concentration (within 2 % up to 44 %). Seeded by the battle date
like the leads. Only 1 km chunks draw floes, at `SeaIceFloeCells` (default
64, 16 m; 32-64) whenever any drawn part of the chunk is below the pack
field's start, the same resolution a channel rebuild uses, so a rebuild
changes only what the channel touches; 4 km and 16 km chunks keep the pack
field (their 125 m and 500 m cells cannot show floes). Channels: a floe whose
centre lies in a channel and whose radius at that centre's concentration is
at most `SeaIceFloePushM` (default 60 m, 0-150; 0 cuts floes only) is pushed
out whole, decided once per floe at its centre from the model's
concentration, so every chunk that draws part of it agrees; in the blend only
up to pack weight 0.5 (about 52 %); larger floes are cut by the ragged channel
edge as before; the carve marks chunks dirty a pushed floe's reach further
(60 m x the farthest polygon corner x 1.5 for the blend, about 122 m) and a
chunk next to a channel builds with the carve, so a floe across a chunk
border goes from both. `IsIce` / `FootprintOpen` read the
same field. Cost: a 64-cell floe chunk builds in about 10 ms on the thread
pool (pack chunk 1-5 ms) with about 10,000-15,000 triangles (pack 32-cell
chunk about 1,600-4,000), at most 64 such chunks. If the calibration fails,
floes switch off with one log line and the pack field is drawn everywhere
(tested by forcing the failure).
Logs: "sea ice floes: ..." at install; under `SeaIceDiagnostics=1` the sheet
report adds the floe chunks built and floes pushed in the last 10 s.

Verify groups `sea-ice-model-and-bindings` (`tests/SeaIceTests.cs`: 7,548
golden points from seaice.py to 1e-9, the review's points, seasons, leap
rows, the tile cache, the access table and speed state machine with equal
quantised tile values and a real track into the pack and back out, the
submarine rule with DepthKeeping's target, the rise ceiling, orders given
back and a model of the snorkelling state, the lead field's ice share, floe
placement, the drift-ice floe field (share, piece sizes against the pack
field, the blend, the pack field bit for bit from 60 %, closed 64-cell floe
chunks, floes pushed out of a channel and nothing changed beyond their reach,
push decisions that agree between chunks at different local concentrations,
the same at 51 % in the blend, dirty marks across a chunk border, a forced
calibration failure falling back to the pack field), the mesher and chunk layout, the double-buffered refill order and
upload budget, the sheet height rule over every sea state, every 0.9.3
member and the IL the design rests on (manual height control, DepthKeeping,
applyDepth's only caller, the Snorkelling state),
Ceto in Assets.dll, the runtime's patch signatures and install order) and
`sea-ice-table` (`tools/tests/test_sea_ice_model.py`). The campaign map and
campaign speed are the next section; campaign routing is a later slice.

### Sea ice on the tactical map (`runtime/SeaIceMap.cs`, `SeaIceMapRules.cs`), 24 November 2026

In any battle whose map shows polar water (standalone missions such as MNO
Ice 01-04 too; no Dynamic Campaign Mod needed) the tactical map's **Layers**
menu gets a **Sea ice (edge, pack, heavy pack)** entry (added once per game
session the first time the map shows ice, on). With it on the map draws the
concentration the battle itself uses (`SeaIceModel` on the battle's calendar
date, `Environment.DateTime`): the ice edge (`SeaIceEdgePercent`, 10 %) as a
cyan line, the heavy pack (`SeaIceSubHeavyPercent`, 60 %) as a navy line and
a pale white-blue fill in five bands (edge/30/45/60/80 %) whose opacity rises
with the concentration, 0.21 to 0.60: the campaign map's colours and alphas
(`CampaignIceStyle`) x 0.70. Hovering over ice shows "Ice 72 % (heavy pack)"
and, on a second line, "ice class none 40 % speed" / "ice class none beset
(steerage way only)" and "submarines held below 30 m outside leads" /
"submarines may surface" (a part off or stopped, `SeaIceShips` /
`SeaIceSubmarines`, is left out of the line). The readout's percentage is the
battle's own 0.05-degree tile value at the cursor (`IceMapStyle.BattlePercent`,
the value `SeaIceTileCache` gives the speed caps and the submarine hold), not
the drawn grid, which is coarser when zoomed out.
Land cells (`TerrainUtils.GetHeightAt` > 0) are left out. It follows the
map's pan, zoom and globe; R.A.T.S. Topographic Map draws its looks into the
globe texture, so the ice shows over them too.

How: the same menu, map and projection members as the Weather layer (above),
bound on their own (no DCM). The concentration grid covers the view plus a
quarter-view padding (nine view probes through `TryViewToGeoPosition`; the
whole circle when the disk is in view), cells square in km (0.05 to 5
degrees, at most 97 x 161 nodes), rebuilt only on a new calendar day, a zoom
that plans another cell size or a pan past the padding (a view centre that
crosses 180 degrees keeps the grid); the next grid's land mask is sampled
3 ms a frame (cells already sampled at that cell size come from a land cache;
"no terrain loaded" heights are not cached) while the old grid stays drawn,
and the new one is swapped in when its geometry is built; the edge and heavy-pack lines (marching squares, saddles
resolved like the fill) and the fill rings (row runs, edge cells clipped to
the line) are built once per grid and only re-projected through
`TryLocationToView` (typed), when the map moves, at most every 50 ms and at
most ~10 % of real time (the gap is 10 x the last redraw's cost); a ring
cut by the globe's limb is left out whole. The canvas goes inside the map,
after its first `RenderedLayer` (the one that draws `MapCamera.MapTexture`,
the globe), so unit symbols, tracks and the Weather layer stay on top; if that
insert throws, or the map has no such child, it goes over the map in its
parent panel (one line). A second tactical map on the same view model (a
popped-out map) does not take the overlay while the first one is shown.

Switches under `[Runtime]`: `SeaIceMapLayer=0` leaves the layer out (on when
absent; needs `SeaIce=1`); `SeaIceMapFill=0` draws the lines only;
`SeaIceMapOpacity=<0.1-1>` scales the fill (default 0.70); `SeaIceMapUnderUnits=0`
puts the canvas over the map in its parent panel (as the Weather layer)
instead of under the unit symbols; `SeaIceMapLandMask=0` skips the land mask.
The fill is drawn as the mission editor's map draws it (`EditorIce.Fill`,
`EditorIce.Paths`): the outline of the ice in blocks of 20 x 30 cells, with no
sides inside a block, as paths of about 24,000 characters of text at most.
Up to 1.2.16 each band was one path with a ring for every run of cells, and
the heaviest band was not drawn in heavy pack at 81.5N (seen 24 December
2026); its text was about 330,000 characters there, now about 22,000. That
the length was the cause is not proven.
More than 60,000 fill vertices in view (never seen in the tests; the whole
northern disk is under 10,000) draws the lines only, with one line. Lines:
"sea ice map layer installed: ..." once per launch; "sea ice map: layer "Sea
ice ..." added to the tactical map's Layers menu (#611), on" at the first
polar battle; on any bind or later failure one "sea ice map layer
unavailable" / "sea ice map layer stopped; the ice in battles is unchanged"
line and only the layer stops; a land-mask failure logs one line and draws
without it. With `SeaIceDiagnostics=1` also "sea ice map bind: ...", "sea ice
map: drawing on the tactical map (in the map, after its globe layer ...)",
"sea ice map: geometry for <r> x <c> cells in <ms> ms (...)" and every 10 s
"sea ice map: <date>; grid ...; <n> grid(s), <k> redraw(s), last <ms> ms, max
<ms> ms; land cache <n> (hits, misses)", with "fill patches drawn of made by band <drawn>/<made> (<n>
chars, <p> paths)" for each of the five bands. Not proven off
the PC: that a canvas inside the MapBase after the globe layer draws under
the unit symbols (else `SeaIceMapUnderUnits=0`), and the land mask far from
the battle's terrain (unloaded DEM reads as water). `SeaIceTests` group 9
proves the grid, plan, lines, fill, land, view box, readout and options;
group 6 every member and the two IL facts the placement rests on, group 7
the install order and switches.

## Sea ice on the campaign map (`runtime/CampaignIce.cs`, `CampaignIceRules.cs`), 21 November 2026

Dynamic Campaign Mod 1.0.4's campaign map (the game's globe) shows the same
seasonal ice as the battles, and surface groups slow in it. `CampaignIce=1`
under `[Runtime]` (default on); `CampaignIceDiagnostics=1` (default off)
logs; `CampaignIceMap=0` / `CampaignIceMovement=0` leave one part out.
Bound lazily on its own like WorldStorms (now, when DCM's assembly loads, or
from a `GameMain.Update` poll every 2 s), installed before the
`CumulativeCombatCosts` return, hash-locked to DCM b816459d, every member
checked first; a mismatch or a later exception logs one line ("campaign ice
... unavailable/stopped; Dynamic Campaign Mod's map and movement unchanged")
and turns that part off.

**Drawing.** DCM's globe drapes four images (fog, land tint, weather, fleet
areas) through `GlobeDrape`, one textured sphere patch each in one
CommandBuffer. There is no layer list a mod can extend without new Unity
materials or edits inside `WeatherRamps`, so the ice uses the weather slot:
- weather layer on: a postfix on the static `WeatherFrame.Build(Request)`
  (DCM's `Task.Run` worker, before `TakeBuilt` uploads with
  `LoadRawTextureData` + `Apply`) composites the ice into `Frame.Pixels`
  (straight RGBA32, row 0 south, `Request.Water` as the land mask), for the
  frame's own hour, so every weather layer and the forecast slider show it.
  `Image` rewrites every pixel each build, so reused buffers never keep old
  ice;
- weather layer off (or before its first frame): `WeatherMapLayer.Frame()`
  runs every map frame and lets go of the slot (`Drape(false)`); a postfix
  drapes SEST's own ice-only texture there (`GlobeDrape.Weather`), built for
  `CampaignState.Now`'s date at 0.1 degrees (coarser past 1 M pixels) on a
  worker (`NavGrid.IsWater` asked only where there is ice) and replaced the
  day the date changes. When the layer comes back its `Drape(true)` takes
  the slot; `Detach` lets it go and its postfix destroys SEST's texture. A
  theatre without ice drapes nothing. DCM's `MapPerf.HideWeather` (the
  Cheats panel's "weather" toggle) hides the ice too, and three failed
  overlay builds turn the ice-only overlay off for that map only (one line;
  the count starts again on the next map). The "composited" log line counts
  only frames that got ice, so "frame 1" is the first polar frame even after
  a Hormuz session.
Style (`CampaignIceStyle`): pale white-blue fill from the ice edge (`IceEdge`,
10 % by default), opacity 0.30 at the edge to 0.85 at the model's 98 %; an
opaque cyan line on the ice edge and a navy line on the 60 % heavy pack (a water pixel at or over the
threshold with a 4-neighbour under it). One 0.25-degree raster per theatre
and date serves every weather frame (`IceRasterCache`).

**Readout.** A postfix on `WeatherMapLayer.ShowHover(MapBase)` appends
"Ice 72 % (heavy pack)" and "Surface groups 10 % speed (beset); submarines
pass under" to the readout's body over water (the point from
`MapBase.TryViewToGeoPosition` as ShowHover reads it, the shown hour). DCM
shows the readout only with the weather layer on.

**Movement.** A postfix on `WeatherEffects.UpdateCaps()` (which rewrites
every at-sea group's `TaskForce.WeatherKnots` on each call from `StepTo` and
`Update`) sets `WeatherKnots = min(weather cap, factor x Logistics.SpeedOf(group,
catalogue))` for groups in ice: a ceiling on the group's full speed (slowest
hull at the telegraph step, damage, convoy and fuel limits), the same kind of
absolute value DCM's own `CapOf` writes, so a stopped or slow group is capped
too. `SpeedOf = min(own, WeatherCapOf)`, so `Advance`, `MapKnots` and
`HoursToRoutePoints` slow a group ordered faster than the ceiling, and the
AI's `Rhythm.ClosingHours` and `Rhythm.Hold`, which plan with
`min(Logistics.SpeedOf, WeatherKnots) x MapFactor`, see what the group can
really make in the ice (without a catalogue the ceiling falls back to
`OwnSpeedOf`). Each group's factor is cached in its entry and worked out
again only when its day, 0.05-degree tile, hulls or catalogue change
(`UpdateCaps` runs twice a step); the per-step path uses compiled field and
method delegates (no boxing) and leaves a group under 39.9 degrees after one
read. The
factor is ice.py's access speed for the slowest surface hull's class at the
group's position on the campaign date (`SeaIceTileCache`, 0.05-degree tiles
per date, the battle's cache; class from `SeaIceRules`, so "none" for every
unit today): 1.0, 0.7, 0.4, and 0.1 for "blocked" (`BesetFactor`: DCM reads
`WeatherKnots <= 0` as no cap and 0 kn gives all-zero ETAs; a group the ice
grew over must still work out). Submarines (`IUnitCatalog.IsSubmarine`,
DCM's `IsSubmarineIni` without a catalogue) pass under. `WeatherKnots` is
`[NonSerialized]`: saves are unchanged. A `Movement.SpeedText` postfix (52 IL
bytes, not inlined) turns "(heavy seas)" into "(ice)" while the ice cap is
the binding one, and a `FleetViewModel.Line` postfix turns the fleet list's
own out-of-fuel text "(out of fuel, heavy seas)" into "(out of fuel, ice)".
Not patched: `HeldByWeather`, `SpeedOf`, `MapKnots` (short
enough for Mono to inline).

**Not in this version.** Routing: `NavGrid` is unchanged, so routes cross
the pack and groups crawl there (masking `_sea` needs `_basin` and
`_coastCells` resets, segment re-validation after `Smooth`'s heightmap
line-of-sight, `IsOpenWater`/`AtSea` handling and pristine copies taken per
`NavGrid` instance past `CampaignSession.NavFor`'s static cache; the review's
list). No "Ice" entry in DCM's layer list or legend, no readout with the
weather layer off, ice shelves not drawn.

Verify group `campaign-map-sea-ice` (`tests/CampaignIceTests.cs`, 237
checks): the raster against `SeaIceModel` at every pixel centre and on
`WeatherFrame.WaterOf`'s own centres, the edge and heavy lines on 36E (15 %
at 71.7N with `SeaIceEdgePercent=15`; the default 10 % line at or south of
it, every slowing concentration filled), fill, the straight-alpha composite, the cache and size limit;
the readout and speed rules; every DCM and game member (hash lock, one-line
refusal); the IL facts (Build writes every pixel before TakeBuilt's upload,
RGBA32, Frame's `Drape(false)`, Detach's release, UpdateCaps rewriting
`WeatherKnots`, `SpeedText`); a real `WeatherFrame.Build` of the polar-north
theatre composited byte for byte, also through the runtime's own Harmony
postfix, after a frame without ice that is not counted; `HideWeather`, the
drape decision and the per-map failure count; movement on real `TaskForce`
objects with a stand-in catalogue through DCM's own `Logistics.SpeedOf`,
`SpeedOf`, `SpeedText`, `HoursToRoutePoints` and the AI's
`Rhythm.ClosingHours` (`Hold`'s use of the ceiling from its IL), the
per-group cache, the out-of-fuel fleet text; the polar test campaigns' ice at
the start, the transit line reaching 30 % ice more than DCM's 100 nm contact
range short of its target, and the transit pair's separation from the other
tests' groups and contact points; the install order and switches.

### Ice visuals and ship effects (`SeaIceWake.cs`, `SeaIceEffects.cs`), 21 November 2026

From the owner's first look ("rendering issues with brightness and the water
in-between the ice top and bottom ... mirror like and very weird when zoomed
out ... would be nice to have path carved and noise / breaking pieces").

**Matt material (`IceLook`).** The sheet was `Standard` at colour 0.94-0.98
over a 0.84-0.98 texture (albedo about 0.9) with smoothness 0.12 and Unity's
default environment reflections and specular highlights: at the grazing
angles of a zoomed-out view Standard's Fresnel term turns even a rough
surface into a sky mirror, and the slab's open far edges let the reflective
sea show through. Now the first shader that loads of Legacy Shaders/Diffuse,
Diffuse (Lambert: sun, ambient and fog, darker at night, no Fresnel, no
reflections; the game itself loads "Diffuse" by name), Standard (with
`_SPECULARHIGHLIGHTS_OFF`, `_GLOSSYREFLECTIONS_OFF`, metallic 0),
Legacy Shaders/VertexLit, then unlit (drawn at 0.6 of the albedo since it
cannot follow the sun). Albedo 0.80 (`SeaIceAlbedo`, 0.5-0.95) with a faint
blue tint (0.955/0.985/1.0, so shaded ice reads cold) over a 0.88-1.00 noise
texture whose mean is divided out; smoothness 0.12 (`SeaIceSmoothness`,
0-0.4); emission off; renderers with reflection probes off, shadows received
and not cast. `SeaIceShader=<name>` tries a named shader first. Under
`SeaIceDiagnostics=1` "sea ice material: ..." logs the shader, colour,
smoothness, metallic and keywords with the scene's fog, ambient and sun, and
every report repeats "sea ice material in use: ...".

**Closed slabs, no sea inside (`IceMesher`).** Before, only 1 km chunks had
an underside, their walls were drawn on both sides and only along the ice
contour (none at chunk borders), and 4 km and 16 km chunks were a bare top
sheet 0.5-1.5 m above the sea: the water showed under and between them. Now
every chunk is watertight: top, underside, and one-sided outward walls along
every boundary edge of the top (the contour and the chunk border), with
explicit normals (top: the polygon's face normal; far chunks straight up, so
coarse ridges do not shimmer; underside down; walls horizontal outward). Near
chunks are 2 m thick (a submarine under a held hold keeps 1 m of water above
it as before); far chunks 3.5 m, which raises their lift cap to 2.5 m so wave
crests stay under the top at range. And the ocean itself is not drawn inside
the slab: Ceto hides water with clip overlays (`WaveOverlay` +
`OverlayClipTexture`, rendered into `Ceto_Overlay_ClipMap`; the game does not
use them for hulls, whose closed opaque meshes simply occlude the sea, but it
builds `WaveOverlay`s in code for its shockwave rings), so every 1 km and
4 km chunk registers one whose mask is the slab's solid cells eroded by one
(two at 64 cells) cell, moved with the chunk on every placement and floating-
origin recentre and killed with it (`SeaIceOceanClip=1`; by reflection; the
report gives Ceto's own `OverlayManager.HasClipOverlay` and
`Ocean.clipOverlaySize`). Each overlay is made with
`OverlayClipTexture.ignoreQuerys = true` (bound like `tex`; missing, no
overlay is made): Ceto's wave queries skip it in
`OverlayManager.GetQueryableContaining` before `WaveOverlay.Contains`, so the
game's per-compartment `QueryWaves(x, z, true)` calls in every physics step
do not loop over up to 124 ice overlays (a cos, a sin and a texture read
each), and a camera under solid pack is never reported as clipped, which
would switch Ceto's `UnderWaterPostEffect` off there (`disableOnClip`, whose
query never sets `overrideIgnoreQuerys`). Drawing is unchanged: the clip map
takes every drawable overlay. Limitation: whether Sea Power's ocean shader honours
the clip map is proven only by the PC look (`SeaIceOceanClip=0` compares);
without it the closed slab still hides the sea between top and underside,
and only a crest higher than the lifted top can poke through (sea state 5+
near the camera).

**Light pass (`SeaIceLightPass=1`, default; 16 Dec 2026).** The review's
stutter near ice (UI Follow-up's list: `SeaIceSheetDriver.Update` about
1.2 ms a frame, with 77-82 ms spikes) had two causes. The first was garbage:
a 1 km pack chunk left about 1 MB behind (the mesher's growing lists, their
`ToArray` copies, three small arrays per cell, then three fresh Unity arrays
on the main thread), a 64-cell floe chunk about 4 MB, so a refill of the
156-chunk layout fed the collector hundreds of MB. Each thread-pool thread now
keeps one `IceMeshScratch`, fills pooled `Vector3`/`Vector2`/index buffers
(`IceSheetRule.BufferCapacity`, at most 16 pooled) and computes the ocean clip
mask itself. The main thread hands the used range to the `Mesh`
(`SetVertices`/`SetNormals`/`SetUVs`/`SetTriangles`) and returns the buffers,
which leaves 2-5 KB per chunk (measured with Mono, `SeaIceTests` holds the
scratch geometry equal to the fresh build). The second was Ceto: about 100
`QueryWaves` calls a frame, each behind a reflection lookup of the ocean, and
every chunk re-placed with five samples in one frame every 2 s (780 calls).
The ocean is now looked up once a frame. Under the light pass the 4 km and
16 km chunks and the superseded ones ride the waves on one centre sample
every 16th or 64th frame while the 1 km chunks round the camera keep five
samples every eighth frame (`IceSheetRule.HeaveSamples`/`HeavePeriod`: about
44 calls a frame instead of 98), and the 2 s re-placing is spread over the
frames (each chunk about every 90 frames; all at once when the origin moves).
The breaking-ice effects stopped allocating per frame (lists, LINQ, a
dictionary, boxed volume and pitch on every frame). `SeaIceLightPass=0` brings
back the full sampling and the 2 s re-placing; the pooling stays. The
diagnostics line (`SeaIceDiagnostics=1`) reports the pass, the Ceto samples a
frame and the pooled buffers.

**Level sheet, clip to the edge, calm sea (23 Dec 2026).** The owner's look at
a Global Command Operations battle in the Weddell Sea in sea state 5 to 7:
"the tile like sections and the water overlapping so much". All three causes
were this sheet's own, none the game's.

- *Tiles.* Every chunk rode its own wave samples, so in a seaway neighbours
  sat metres apart and each chunk border showed as a straight step.
  `SeaIceLevelSheet=1` (default) puts every chunk at one height, the ocean's
  own level (`Ceto.Ocean.level`) plus the lift (`IceSheetRule.SheetY`), makes
  the slab 6 m thick on every level, and draws each chunk 0.1 % larger so its
  top laps over its neighbours'. Only the 1 km chunks next to a surface unit
  still go down to its waterline. The sheet no longer samples the waves at
  all. `SeaIceLevelSheet=0` is the 1.2.3 behaviour.
- *Water over the ice.* The ocean clip covered only cells whose neighbours
  were solid too: 23 % of the drawn ice of a 1 km chunk of 75 % pack had sea
  drawn over it, 65 % of a 4 km chunk, and all of a 16 km chunk (no clip
  there). The mesher now rasters the drawn outline itself
  (`SeaIceClipTexels`, default 128 a side; a texel clips when all of it is
  under the top), eroded by `SeaIceClipErode` texels (default 1) for the clip
  map's own blur, on all three levels: 4 %, 14 % and 38 %.
  `SeaIceClipTexels=0` is the old cell mask.
- *The sea itself.* `SeaIceCalm=1` (**off by default since the PC test of
  24 Dec 2026**: the leads were exactly as rough with it as without, so
  Ceto's ocean shader does not honour the height mask; with 0 the sheet lifts
  up to 3 m and the floes stood clear of the sea): the pack damps the swell. The
  overlays carry a Ceto height mask (`OverlayHeightTexture.mask`, mask mode
  `WAVES`: `OverlayManager.QueryWaves` scales the wave height by 1 - mask, and
  the height overlay pass hands the same mask to the ocean shader), 1 on the
  ice and at its edge, easing off outside, and rising with the concentration
  between floes (`IceMesher.CalmAt`). The lift is then capped at 1 m (3 m
  without the mask). The 4 km and 16 km chunks' masks are for drawing only;
  the 8 km square of 1 km chunks round the camera shares one mask
  (`CalmNear`, 31 m texels) that also answers wave queries, so hulls and bow
  pieces near the camera ride the flat water that is drawn, for one overlay
  test per query.

Not changed: the outline itself. The 4 km and 16 km chunks contour the lead
field on 125 m and 500 m cells, so their holes are polygons, and where two
levels meet (4 km and 32 km from the camera) the shapes do not line up.

**PC check (not run: written while the owner was playing).** In an ice battle
in sea state 5 or more, from a high view and from a ship's deck: no straight
steps between chunks; no teal sea over the ice away from the edge; the sea
flat inside the pack and rough outside it; a ship at the ice edge sits in the
water that is drawn; frame time next to ice no worse (the `SeaIceDiagnostics=1`
line reports the level, the clip texels and the calm masks). If the sea is NOT
flat in the ice although the log says the calm sea is on, the ocean shader
does not honour the mask: set `SeaIceCalm=0` (the lift cap goes back to 3 m).

**Smooth edge, rounded far ice, surface picture (24 Dec 2026, for the update
after 1.2.4).** Three more `[Runtime]` switches, each default on and each `0` =
the look before it:

- `SeaIceSmoothField`: the sheet (and the hull contact test, which must read
  the drawn ice) reads the concentration bilinearly between the 0.05-degree
  tiles (`SeaIceTileCache.Smooth`). Before, the ice edge and the ice share
  stepped along tile borders: straight lines 5.6 km long north-south. Speed,
  submarines and the map keep the tile value.
- `SeaIceFarSmooth`: 4 km and 16 km chunks contour two octaves of value noise
  at 5.5 and 3 cells a wavelength on lattices turned off the grid, with their
  own quantile table (the ice share is kept within 3 points). Before, they
  sampled the pack field's 160 m detail every 125 m or 500 m and every lead
  came out as a polygon. Measured on a 75 % chunk: outline 417 -> 211 wall
  pieces (4 km), 709 -> 227 (16 km); build 1.35 -> 1.05 ms and 1.99 -> 1.04 ms.
- `SeaIceSurface`: a 512-texel picture of plates, cracks, thin grey patches
  and snow drift (`IceLook.SurfaceTexture`, repeats without a seam, mean
  brightness divided out so `SeaIceAlbedo` keeps its meaning) replaces the
  faint 128-texel noise; 256 / 1024 / 4096 m a repeat by level, UVs anchored
  in the battle frame so it runs on across chunk borders. Cost: one 512 x 512
  texture with mip maps (1.4 MB) and about 0.4 s once when the first battle
  with ice makes the material; nothing per frame.

- `SeaIceEdgeSlope` (added after the first PC look, where near floes showed
  straight box sides and the sea and its foam lay over the near half of a
  floe): every outline point lies 0.3 m under the level sea, whatever the
  lift, and the top slopes down to it over the outline's cell (15 m on a floe
  chunk). No vertical white side stands out of the sea, and what the sea
  covers is the foot of a slope. Seen from above the mesh, the clip and the
  hull contact are unchanged. `0` = vertical sides.
- `SeaIceFacets=1` brings back the per-cell shading of 1.2.3 (a checkerboard
  in heavy pack; default 0). `SeaIceCalm` is off by default (see above).

PC results of 24 Dec (beta, missions "MNO Ice Test A/B"): smooth field, far
field and surface picture seen and judged a clear gain; the checkerboard gone;
`SeaIceEdgeSlope` not yet seen. Earlier check list: the start-up log
line "sea ice sheet look: ..."; a high view over 70 to 90 % ice (leads with
rounded outlines out to the horizon, cracks and plates on the ice); a deck
view (the picture must not look stretched or swim when the camera moves); the
frame rate against the three switches at 0; a ship entering the pack still
slows where ice is drawn at its bow.

**Channels (`IceCarve`, `SeaIceCarve=1`).** The speed postfix records every
surface ship moving at 1 kn or more through ice at or above the sheet's edge
(10 %), five times a second, as segments every 25 m in the battle's geo frame
(so recentres do not move them), carved 1.5 x the hull's beam wide
(`ObjectBaseParameters._dimensions`, the renderer bounds; half width 16-60 m)
with ragged edges (+-30 % value noise at 14 m and 37 m). A channel refreezes
over `SeaIceCarveMinutes` (default 45, 5-240) of game time in 12 steps: width
and openness close linearly, then the segment goes. Game time is the game's
mission clock `GameTime.missionElapsedTime`, which follows every time
compression (Unity's `Time.time` does not above 10x: `GameTime` caps
`Time.timeScale` at `_physicsTimeScaleCap`, 10, and advances its own clock by
`TimeCompression x Time.deltaTime / Time.timeScale`); refreeze, the own-track
grace, the five-a-second wake records, the submarine hold's half-second
re-decision and the surface-unit marks run on it, and "seen recently" windows
span at least three frames of game time, so at 5000x (a minute or more per
frame) a ship still records a segment every frame instead of a "jump" or a
"gap". On-screen message throttles and the sounds run on real time. Without
the clock binding the four ship effects stay off. At most 4,096 segments are
kept per battle (the oldest dropped); a new battle starts empty. Every change
marks the 1 km chunks it touches; once the change is in a published snapshot
those are rebuilt (at most four at a time, the old mesh drawn until the new one
is ready) at 64 cells (16 m) so the channel shows with ragged edges; 4 km and
16 km chunks do not show channels (their cells are 125 m and 500 m). Snapshots
(the immutable view the mesher threads and the speed rule read) are built at
most every 0.25 s of real time and incrementally: only the 1 km chunks that
changed get new index objects, the rest are shared with the snapshot before
(review: a full rebuild per new segment cost about 1.2 ms and 260 KB at the
cap). The speed rule counts ice in another ship's channel as
`c x (1 - 0.8 x openness)` (fresh channel through 65 % pack: 13 %, caution,
0.7 x flank instead of steerage way), the ship's own last 2 minutes of track
excluded; the lightest ice ahead and the escape test's reference are eased by
the same openness, so a blocked ship in a refreezing channel still escapes at
0.4 x flank toward lighter ice (review: easing only the ice here turned 0.4
into 0.1 there). Submarines are deliberately not released under a channel: the hold
reads the lead field only (a channel is brash-filled, at most 120 m wide,
refreezing, with ridged edges).

**Bow pieces (`IcePieceSim`, `SeaIceBreakup=1`).** For the three nearest
ships breaking ice within 3 km of the camera, up to 5 pieces a second at full
intensity within 1 km, fewer out to 3 km (share 1 at 1 km, 0.5 at 2 km, 0
from 3 km)
(intensity: speed / 14 kn x concentration / 80 %, both capped at 1; nothing
under 1 kn, below the edge or in open water; a fresh channel's eased ice
breaks less), from beside the bow, pushed outward (0.3-3 m/s) and a little
aft, slowed by water drag (5 s), yawing and pitching/rolling up to 8 degrees,
1.2-4.5 m across, living 14-30 s and over the last 35 % sinking 0.6 m and
shrinking to 0.3: they settle into the channel edges. One procedural
7-sided closed prism mesh on the sheet's material, pooled objects
(`SeaIcePieceCap`, default 120, 0-600; when full a new piece takes the slot
of the lowest-share piece, the oldest among equals, and never one of a nearer
ship, so the pieces at the ship the camera is on settle instead of being
recycled for distant breakers),
placed every frame from battle-frame metres through the game's geo -> Unity
conversion and Ceto's wave height.

**Sound (`SeaIceSound=1`).** The game ships no ice sound. For the three
nearest breaking ships within 5 km: a looped 3D source at the bow playing the
game's own hull wash `audio/ships/Ship-Flow` pitched down to 0.55-0.8 (a
grinding rush; `SeaIceSoundClip=`), volume 0.12-0.7 by intensity
(`SeaIceSoundVolume`, 0-2). No crack sound by default (`SeaIceCrackClip=`
empty): the game has no ice-crack sample, and its small-explosion hit sound
(the earlier default) reads as a hit on a nearby ship. An owner who names a
clip gets one-shot cracks pitched up 1.35-1.75 at a quarter volume, every 6 s
at low intensity down to 1.4 s at full, at most one every 0.5 s overall, all
timed on real time and only at 1x or slower. Above 2x time compression every
breaking sound is muted (the loops fade out and stop). Clips are loaded through the
game's `ResourceLoader.getAudioClipResource`; the audio types are bound by
reflection; each source goes to the ship's own mixer group when it has one so
the game's volume settings apply. A clip that does not load is logged once.

**Breaking noise (`SeaIceBreakNoise=1`).** Up to 8 dB x intensity is added to
a surface ship's radiated noise while it breaks ice, on the path passive sonar
uses: a postfix on `SonarAcoustics.BroadbandTargetSLDB(SensorData, ...)`, the
target broadband source level (base noise + flow noise x knots + cavitation,
dB) from which `Sonar.ProcessPassiveContact` builds every passive contact (its
broadband bands derive from it), for the breaking ship's own `SensorData`
(every vessel gets its own). The passive batches run on worker tasks, so the
dB per `SensorData` sits in a thread-safe table that the main thread writes
(and zeroes for ships not seen breaking lately). Review: the earlier
`Vessel.getNoise` postfix never reached passive detection; its only live
caller in 0.9.3 is `SonarTickCache.BuildEntry` (`AswSimulation=1`), the
ship's level as an interferer. That postfix is kept with the same dB, by
choice: a ship that is louder as a target is equally louder as a masking
interferer for contacts near it, which is what a noisy icebreaker does; in
other ASW modes it has no effect.

All four switches default on and fail closed with one log line (they ride the
ship speed postfix: `SeaIceShips=0` turns them off too; pieces and sounds also
need `SeaIceSheet=1`). A part switched off by a failure (its own, or the
ship hook's) has its looped sources stopped and its pieces hidden on the next
frame, and its postfixes gated. Diagnostics every 10 s: "sea ice channels: <n>
segments in <n> carve cells ... over <n> chunks ...; <n> snapshots published
(last: <n> chunks rebuilt, <n> shared) ...; refreeze 45 min of game time
(clock GameTime.missionElapsedTime, compression <n>x) ...; breaking noise
added to passive target levels <n> times, to interferer levels <n> times",
"sea ice effects: bow pieces <n> alive of cap <n> (... <n> not spawned for a
nearer ship's ...); sounds ... loops playing, cracks <n> played, <n> held
back by the rate limit, <n> frames muted by time compression above 2x ..." and, in "sea ice visuals",
"slabs closed ...; ocean clip overlays <n> (...); channel chunks <n> at 64
cells, <n> rebuilt". `SeaIceTests` group 8 checks the material values, the
closed-slab topology and normals (watertight by position, normals with the
winding) for near, edge, carved and far chunks and the piece prism, the clip
mask, the channel's width, raggedness, refreeze steps and timing, dirty
chunks and bounds, the speed rule in a channel (with the review's trapped-ship
case), incremental and throttled snapshots against a full build, game-time
windows and records at 5000x, the piece pool's cap, lifetimes, motion and
distance shares, the breaking intensity, the sound rate limit, the
time-compression muting and the added noise, and the new 0.9.3 and Ceto
members (`SonarAcoustics.BroadbandTargetSLDB` on
`Sonar.ProcessPassiveContact`'s target path, which never calls `getNoise`;
`getNoise`'s caller `SonarTickCache.BuildEntry`; per-vessel `SensorData`;
`GameTime.missionElapsedTime`, `TimeCompression`, `deltaTime` and the
`_physicsTimeScaleCap` cap; `OverlayClipTexture.ignoreQuerys`, read by
`GetQueryableContaining` before `Contains`; `UnderWaterPostEffect`'s
`disableOnClip` query without `overrideIgnoreQuerys`; `Vessel.getNoise`,
`getVelocityInKnots`, `_dimensions` as the renderer bounds,
`ResourceLoader.getAudioClipResource`, the game's `Shader.Find("Diffuse")`,
`WaveOverlay`'s constructor, properties and placement, `OverlayManager.Add`
and its Kill handling, `Ocean.OverlayManager` and `clipOverlaySize`,
`OverlayClipTexture`).

## Ice shelves and icebergs in battles (`runtime/IceFeaturesBattle.cs`, `IceShelfRules.cs`, `IcebergField.cs`), 25 November 2026

This is OFF by default. Nothing changes unless `plugins/sest_runtime.ini` `[Runtime]` sets `IceShelves=1` and/or
`Icebergs=1`. The pack's ini files do not list these switches, so a missing switch means off.

- **`IceShelves=1`:**
  - Antarctic shelf fronts are drawn as ice cliffs near the camera.
  - Ships are stopped 0.1 nm off a front, and submarines 2 nm off. Both distances are estimates.
  - The rule is a postfix on `Compartments.UpdateWantedVelocityInKnots`, the method the sea-ice speed cap uses.
  - Each postfix only lowers the wanted speed, so the stricter cap wins.
- **`Icebergs=1`:**
  - Icebergs are placed from the weather branch's regional-monthly climatology: WMO size classes, 17 regions, a source per number.
  - The same battle date and `IcebergSeed` give the same icebergs.
  - They drift, but never onto land or into a shelf: a berg that would stays where it is, grounded.
  - They melt only if `IcebergSstC` is set. A drawn berg's mesh is rebuilt once it has melted more than 10 %.
- **When:** nothing is drawn until the mission has finished loading (`SceneCreator.IsLoadingDone`, as the sea ice
  waits), so never on the campaign map or menus. The battle date is then read, retried once a second until it can be;
  until then there are no icebergs (no date is invented).
- **`IceFeaturesDiagnostics=1`:** logs the binding, counts and holds.
- **If binding fails:** each part fails closed with one log line. If nothing binds: "ice features not installed; native
  behaviour kept".

The data is `runtime/IceFeaturesData.g.cs`, generated on `sest-dev/serene-bardeen-nvnmk9` by
`integration/environment/tools/make_ice_features_data.py`. The source and all the options are in that branch's
`integration/environment/runtime-drop-in/ice-features/README.md`, along with the battle-part tests against stub game
types (6771 checks).

`tests/IceFeaturesTests.cs` holds the pure checks. Built here, it skips the battle part: 6733 checks with Mono `mcs`.
`build-roslyn.ps1` compiles `IceFeaturesBattle.cs` into `SEST.RuntimeFixes.dll` with the rest of `runtime/`, so the code
ships in the R16 candidate; only the switches above keep it inactive. Its battle part has no test against the game
assemblies here (the stub-type tests are on the weather branch). NOT in-game tested.

## Admiralty results recorded when filed (`runtime/WorldOperations.cs`)

A postfix on DCM's `Admiralty.Queue(OrderOutcome)`, the only place a result
enters `CampaignState.Outcomes`, keeps the outcome reference with its
campaign scope and coalition. The next service sample evaluates it, after
`Admiralty.OnCaptured` has reset the `Issued` of an order taken while only
on offer. Evaluation, the `SEST-WORLD-SERVICE-1` six-field line, the keys
(order or operation ID plus acceptance ticks), the same-side, Completed,
accepted and not-moot rules and the Runtime 1.6.3 legacy key are unchanged.
The unread-paper scan remains as the fallback; an outcome both unread and
filed counts once. Filed results are released only after a successful merge
(kept for the 30 s retry), change the evidence signature so a paper read
within one sample still merges, are flushed when the campaign closes, and
at most 512 wait. If the hook cannot bind or attach, one line is logged and
the unread scan continues. The Service tab and `setup/RIBBONS.txt` now say
results are recorded when filed, read or not; results filed before 1.6.5
count only if their paper was still unread under a Runtime that recorded
them (orders from 1.6.3, operations from 1.6.4).

## Checks

New verify group `runtime-mission-awards` (`tests/MissionAwardsTests.cs`):
Cecil contracts on the captured game and DCM images (the snapshot's call
order and the gate's branch targets, the award overloads' callers and size,
the player's weapon-report row and the counters each report lambda sets,
the ribbon-rule helpers by signature, the INI comment separators, the
objective, result, survivor and weapon-report members,
Admiralty.Queue/Read/Paper/OnCaptured and the sim-before-UI order) and
behaviour on the captured types (grammar and fail-closed parsing, native
nation filtering, all 32 objective flag combinations, nolaunch counting,
merge order and the native row round trip, the persistent set, the real
Harmony postfix, the void finalizer's rethrow with the original stack, the
mission-index guard, and the grant against an in-memory `IniHandler`). `native-bindings` binds `MissionAwards`;
`world-service-and-strike-bindings` drives DCM's real Queue, Read and
OnCaptured and checks that Runtime 1.6.4 (R12 Final) reads the record.
`build-workshop-support.py` accepts R12 and R13 revisions; the repair note
names R13. Under mono the patched native grant itself cannot run (Unity's
`Singleton` lookup), so the grant is a PC check.

PC checks: complete Red Line RL05 (`[Mission15]`) at CostlyVictory or better
using only countermeasures: the log line says AWARDED with launched=0 and
rounds=0, the debrief awards row and the Service Record show the ribbon with
its citation, date and rank; repeat with one torpedo (not met: nolaunch, the
native award still granted) and with only noisemakers or decoys (eligible).
Confirm RL05's task force has no AI escort that could fire, or that one
firing correctly disqualifies the mission.
Recover the pilot in RLC1 (`[Mission11]`): rescued=N matches the debrief's
survivors. Replay a completed mission and reload saves: the ribbon shows
once. A commander nation selector grants only that nation. `MissionAwards=0`
grants nothing. Complete an accepted Admiralty order and an operation's
final phase, close each paper at once, and check F11 Service counts both; a
port captured while its order is only on offer is not counted.

# R12 — World Operations and strike features included in Workshop

## World-battle preparation and exit refinement, 9 November

UI Follow-up 1.4.10 adds a native preparation checklist at the opening of a
paused world-campaign battle. Start preparation dismisses it while leaving
the clock paused; the player arranges aircraft, formation, sensors and orders
before explicitly unpausing. Replays get their own checklist. A mid-battle
save, an already unpaused game and ordinary SEST missions are not interrupted.

In a world battle the native pause menu's Exit caption is now End battle... .
Its original command still opens the native debrief. The campaign's existing
return confirmation keeps its full consequence warning, with an added note
that victory is not required. No outcome, loss or campaign-state calculation
is replaced. Quit-game wording and other pause-menu commands are retained.

The 19:10 PC capture confirms the original R12 payload was installed and the
game returned through battles normally. The new presentation still needs PC
rendering/interaction acceptance. Managed checks cover opening/replay/save
gating, inspected bindings and preservation of the original exit command.

The canonical Steam upload now carries the reviewed feature installer and
five-DLL beta payload in an inert archive under beta-support/. The normal
SETUP command stages/enables it on the exact supported game build, using the
existing probe, hash checks, Identify migration and original restore journal.
Stable active plugins remain in plugins/. Rerunning SETUP recognises an exact
Steam refresh of those active plugins and reapplies the bundled features.
Unknown installed code and changed native/author references remain refused.
No branch switch, game-DLL replacement or native save editing is performed.

This changes distribution and setup. R11 feature code (Runtime 1.6.0 / UI
1.4.9) and its world/cost/ribbon/strike behavior are retained. Native rendering
and gameplay acceptance still require PC testing. Historical records follow.

# R11 — modernised worldwide campaign, service ribbons and strike refinements

Target: the owner's 9 November 13:50 Brisbane capture, Sea Power
0.8.7-261107 (`499675cd…`). Runtime is 1.6.0; paired UI is 1.4.9.
The original world and complete regional expansion ship as one new-game
entry. Expanded-save ID `sest.world_sandbox_2028.regional` stays unchanged.
The original definition is archived for reversible legacy-save activation.
New campaign content requires a new game; existing saves keep their state.

F11 on the DCM strategic map offers Overview, Forces, Costs and Service in
a native movable/resizable/pop-out window. Campaign credits stay separate
from USD catalogue estimates. Service uses a versioned, atomic, independent
profile ledger; native DCM saves and commander records are not rewritten.
Native final-mission ribbons are added to the four authored SEST campaigns.
Existing third-party ribbons are retained. Auto-resolves do not earn manual
service, and theatre progress requires a recorded engagement position.

The current Coordinated Strike Tool keeps its own IMGUI controls and launch
logic. SEST adds shared colours and planned/remaining weapon-cost estimates,
and, with Pop-Out Windows (2.0.1, and 2.1.0 since 15 December), a "Pop out"/"Return" button in the F8
panel's title strip. Pop-Out 2.x floats only Noesis windows (each in a
desktop window of its own) and has neither an IMGUI path nor the 1.4.1
monitor surface, so SEST gives the panel a Noesis carrier window
(StrikePanelViewModel) that Pop-Out floats through its own Move, and shows
the author's panel in it: while popped the author's window is held at (0,0)
with a see-through copy of its frame style, and the GUI.CallWindowDelegate
pass for window 0x5EA90 draws the real frame and DrawWindow into a
RenderTexture shown by an Image. Clicks, wheel and keys on that Image are
queued and given to the window function one per frame in place of its
Repaint pass. Game-window clicks and keys never reach the popped panel. F8
hide or mission end removes the carrier and keeps the choice; Return (ours
or Pop-Out's menu) and closing the carrier dock it and forget the choice.
Any error docks the panel and withdraws the button for the session. On by
default; StrikePopOut=0 under [Runtime] removes it and StrikePopOutFlip=1
turns the picture over. Checked on the owner's PC on 15 December 2026 with
Pop-Out Windows 2.1.0 on Build 261204b (see the dated section at the top).

Topography 1.5.1 retains the author's removed-option fallbacks; only its
remaining shallow-water threshold is changed. The older 1.5.0 recipe remains
supported. Both inspected flat-only DLLs are held on this globe build.
Current Pop-Out Windows is hash-reviewed. DCM's salvo-hold patch targets the
new automatic-fire method and preserves the author's anti-ship-only filter
and the game's existing blocks. Original author DLLs remain unchanged.

See [R11-PC-TESTS.txt](R11-PC-TESTS.txt) for installation, limitations and PC
acceptance checks. This is a private beta candidate. No Unity or Noesis native
rendering, full campaign progression or Steam publication occurred here.
The canonical stable upload continues to carry stable code; the new beta UI
is delivered separately. Earlier implementation records follow for provenance.

## Historical R10 record

# R10 — Topographic Map restored for the captured globe beta

The 23:53 Brisbane capture confirms R9 is installed on 0.8.7-261107
(`499675cd…`) and Missile Control, Test Range and Optimal Target Distance
now report successful startup. The capture still holds both Topography DLLs.

R10 admits the captured SeaPowerTopo 1.5.0 globe DLL through a hash-pinned
private adapter. Only AnchorChain.dll changes from R9; Runtime 1.5.5, UI
1.4.8, the Identify data shim and the bootstrap retain their existing bytes.
Original author Workshop files, configuration and data are retained.

The game removed Globals._heightMultiplier and _underWaterDepthFactor.
Four reads in the author's HeightReader constructor now use the game's
fixed factors (land x1, water x2). Its existing metre-based raster also uses
the native 50 m shallow-water boundary. The game works in world units here;
the adapter preserves the map's metre units rather than mixing them.

All remaining Topography native operands resolve, CLR type discovery passes,
388 other method bodies retain their behavior, and all 65,536 signed DEM
sample values agree with native scaling after native metre/world conversion
within float round-trip tolerance (maximum 0.00390625 m). The author map-layer
constructor, day/night getter and all three lifecycle/render hook targets
are checked. The map-render hook still waits for Noesis initialization.
These are managed checks; no Unity/Noesis map was rendered in this build.

The author's current source independently documents the removed settings:
https://github.com/struckl/SeaPowerTopo/commit/635a7df109a97f8899f235f462bb7f8d44d99803
The original author is Lukas Struckl; its MIT notice is included. R10 adapts
the captured DLL locally rather than replacing its Workshop binary.

SeaPowerTopoFlat stays held on this globe game. Other R9 feature holds and
the ExtendedGuidance-off profile stay in place. This is the globe/LCC map
port; it does not enable the legacy flat-map DLL on beta.

## Install and check

Close Sea Power, extract R10 into a fresh folder and run Repair-Beta-Startup.cmd
for the existing R9 installation. Start a mission, open Map Layers and turn
on Topography (or its title-bar mountain button; default hotkey F6). Check
terrain shading, sea depths, cursor height, aircraft terrain clearance and
submarine depth/thermal overlays. Pan and zoom, switch day/night looks, try
the mission editor, then start a second mission. Check for startup errors
and responsiveness. Quit and run Capture-Repair-Results.cmd.

This is a private beta playtest repair. The canonical stable Steam upload
is separate and unchanged. R10 map rendering still needs the PC check.

## Historical R9 implementation record

# R9 — startup and Identify broadcast repair, 8 November 2026

The 22:23 Brisbane PC capture confirms R8 was installed and the game is
0.8.7-261107 (`499675cd…`), the same assembly R8 targets. The combat-cost
screenshot shows current-mission weapon and lost-store prices, including
AGR-30 at USD 70,000. It does not verify all other gameplay checks.

R9 updates the bounded loader and its private author-image adapters. Runtime
1.5.5 and UI 1.4.8 retain their existing feature implementation. Original
Workshop DLLs and data remain unchanged. The canonical stable Steam payload
is still separate.

- Missile Control 0.1.18: accept the native far-field G-limit field load. The
  author's full startup validator and its real steering transpiler are run
  in the managed checks.
- Test Range 0.2.4: bind the new fourth `GetSensorRange` argument. Its existing
  sensor postfix receives the same instance, target, ammunition and result.
  Both real author countermeasure/result validators are checked.
- Optimal Target Distance 1.2.2: group all seven native shared-launch accesses,
  including the fourth timer write after failed launch. The incompatible
  optional AAW interception subfeature stays uninstalled (`Ready=false`);
  native target rules remain and the other plugin features are retained.
  Since 1.2.3 the author's file accepts the shared-launch layout itself and
  loads unadapted; 1.2.4 (`176d88d7…`, 29 Nov) also follows 261123's
  `MatchesTargetCategory`, so its AAW interception installs (`Ready=true`).
- Identify Expanded: all three sender-selection player checks reject an
  unassigned object before reaching the native taskforce getter. This fixes
  the captured `FindSender` null-reference path for stop/surrender broadcasts.
- Native Windows helper DLLs are excluded before CLR metadata discovery.

## Features held on this exact game image

These exact captured author images reject the game's hook contracts and are
held before CLR load: Exterior Cameras (both duplicate copies), K5 Kraken
contact strike, XQ-58 shadow contacts, Alpine scoped runtime fixes (both copies),
MV-75/Cheyenne II systems, EC-2 comms jamming and MV-75 crew escape. Their data
and models remain installed. These are unavailable features, not repaired
feature ports. R9 does not bypass their author compatibility validators.

The preceding holds also remain: EnhancedDecoyMod, both Topographic Map DLLs
and MultiStageMissiles. ExtendedGuidance remains off by the SEST profile.
Original author files, saves, campaigns and Identify data are retained.

## PC test

Close Sea Power, extract R9 into a fresh folder and run Repair-Beta-Startup.cmd
for the existing R8 installation. Test startup, then select an owned unit and
use Identify stop/surrender orders on a contact. Check Test Range and missile
control as well as F11 current/previous/campaign costs, debrief, continuation,
preparation, Contacts/formation pop-out, compass, SAR and Osprey fuel.
Quit and run Capture-Repair-Results.cmd. The managed checks execute no Unity
launch, Noesis rendering or flight. This repair is a private beta playtest;
Steam uses the separate canonical stable upload after its gameplay checks.

## Historical R8 implementation record

# R8 — game assembly captured 8 November 2026

R8 supersedes R7 for the newly captured `Seapower-Scripts.dll` (`499675cd…`, Steam build 26502734). Noesis (`7b1fd6a6…`) and the 110 recorded plugin/game DLL entries are unchanged. The assembly hash, rather than a possibly stale Player.log version label, identifies this target.

Runtime 1.5.5, UI 1.4.8 and the bounded loader are compiled against these captured references. The Dynamic Campaign Mod night-sensor call appends the new native `nation=null` default, retaining native nation inference. The exact rewritten call and the new method contract have managed regression checks. Unknown game hashes remain inactive.

R8 retains the preceding feature implementation and exact-hash author adapters. EnhancedDecoyMod, both Topographic Map DLLs and MultiStageMissiles remain held for the compatibility reasons below; ExtendedGuidance remains disabled by the SEST profile. No new author plugin binary was substituted.

Close Sea Power and use the R8 repair with the original candidate journal/backups retained. Test startup, F11 costs/history, mission debrief/continuation, preparation, Contacts/formation pop-out, compass, SAR and Osprey fuel use. Managed and installer checks do not execute Unity gameplay or native Noesis rendering. Stable UI Follow-up 1.4.6 is a separate canonical payload and requires its own stable-build rendering check.

## Historical R7 implementation record

# R7 — beta Build 261106, captured 7 November 2026

This candidate supersedes R6 for the captured 0.8.7-261106 game. It keeps the owner's beta branch selected and upgrades the five-file candidate in place with verified backups and rollback. It is a managed-test candidate requiring a PC gameplay test, separate from the canonical stable Workshop payload.

- Runtime 1.5.4 and UI 1.4.7 bind the new game/Noesis hashes and Combat Cost Tracker 0.8.0 visibility state. Pop-Out Windows 1.1.3 is retained.
- Debrief rows accept the native trailing nation argument.
- The unchanged campaign and sub-ammunition plugins receive bounded property/terrain/fuel-refresh API bridges. SAR terrain queries append the native demPeak=false default. Osprey distance-based fuel consumption converts native cruise distance to kilograms with the native consumption ratio and BurnFuel API. Check hover and converted-flight fuel use on the PC.
- Updated author releases of WeaponLauncherEffects, SubModelStabilization, OptimalTargetDist, MissileControlMod, ParallelRangeProbe and TestRange load directly; their older pinned R5/R6 adapters are not applied.
- The beta LoadoutManager is used; its stable-only LoadoutManagerForLive duplicate is skipped before CLR load.
- EnhancedDecoyMod's single-attacher model is incompatible with the new multi-round countermeasure system and is held before CLR load. Both captured Topographic Map DLLs and MultiStageMissiles have removed native APIs and are also held. Their data stays installed; native countermeasures and native missile staging remain. ExtendedGuidance stays disabled by the SEST profile, even though its old field-layout defect was fixed by the author.

## PC checks

Close Sea Power, extract the R7 ZIP into a fresh folder, and run Repair-Beta-Startup.cmd for an existing candidate. For a fresh installation, use 1-Stage-Beta.cmd, launch to the menu then quit, and use 2-Enable-Beta.cmd.

Check startup, F11 current/previous/campaign totals and Redback prices, mission debrief and continuation, preparation, Contacts/formation pop-out and return, compass on unit video, SAR routing, and Osprey launch/conversion and fuel use. Quit and run Capture-Repair-Results.cmd. No Unity rendering, input, launch or flight has been verified by the local managed tests.

## Historical R6 implementation notes

The material below documents the preceding 261026 candidate. Its claims and PC check log strings are historical; R7's current behavior and limitations are listed above.

# Beta compatibility candidate — full pre-beta SEST feature implementation

This candidate targets **beta Build 261026** (`3005bc6d…`), keeping one existing
SEST Workshop item (`3812461539`). It restores the Runtime/UI feature code for
beta testing. It does not change the Steam branch or replace campaign/data packs.
The earlier stable restore ZIP is superseded for this task.

## R6: seven more author plugins

Built on 7 November 2026 on R5. R6 changes only the loader (`AnchorChain.dll`):
it adds seven hash-pinned adapters, one file each
(`beta-anchorchain/source/AssemblyAdapters.<Plugin>.cs`, with any bridges in
`BetaCompatibilityCalls.<Plugin>.cs` and its managed checks in
`tests/BetaApiTests.<Plugin>.cs`). The loader finds each `<Plugin>Adapter` by
reflection; Prepare lets a held-back image through only when an adapter is
pinned to its hash, and accepts only the native-field findings that adapter
names, re-checking the written image. Each adapter was built against its
investigation and an independent verification, then reviewed again against
the IL before it was merged; every review cleared it to ship with minor
findings only. 14 images now adapt (R5's seven with unchanged audits); 751
managed API checks pass, against 63 in R5.

| Plugin | What it brings back on the beta |
|---|---|
| OptimalTargetDist 1.2.1 | SystemGroup launch sharing (per-bank launch timers) |
| MissileControlMod 0.1.16 | vertical launch and tip-over, TVC turn bonus, SS-N-26 Lo-Lo profile and ring |
| ParallelRangeProbe 0.12.0 | its WorkerExpansion sensor and priority workers (CPU only) |
| TestRange 0.2.3 | the F10 Test Range tab, salvo spawning, chaff and ECM switches |
| BetterTacMap | its map layers, hotkeys and label lines |
| AutomaticSAR | automatic search and rescue for ships, submarines and helicopters |
| OspreyMechanics 1.1.45 and OspreyDeckOps 1.1.36 | the V-22 rig, hover flight, SV-22 dipping sonar and deck operations |

(R16 note: this row is the 261026 record. On 261123 the current images are
OspreyMechanics 1.1.46 and OspreyDeckOps 1.1.37, each with its own adapter;
see the MV-22 Deck Operations paragraph in the R16 section at the top.)

Still not restored, by design: MultiStageMissiles 1.7.17 (the beta's flyout is
Burst-compiled over native buffers; only the author can port it, and until
then MissileControlMod's staged rounds stage natively and the SS-N-26 hands
off after about 6 s), ParallelRangeProbe's TrajectoryPreview (needs an author
kernel), UiWorkerProbe and CombatWorker (performance only; nothing is lost),
and ExtendedGuidance 0.9.7, which SEST keeps off on both builds.

Corrections to the R5 notes below, from the independent checks of 7 November
2026. WeaponLauncherEffects suppressed the game's own launch smoke only on
the Mk 41, Mk 41 quad and Mk 35; SA-N-9's smoke is blanked by the pack's own
data and ExLS defines none, so the conclusion stands (all six fired with no
launch effect) but the stated reason was too broad. For the authors: neither
fix is "a few lines" that also suits the stable build. Appending the beta's
`failedLaunch` flag alone would break WeaponLauncherEffects on 261021; a fix
for both builds needs a signature-tolerant lookup and the result gate only
where `launch` returns bool. The Burke horizon bars are stabilised only while
a helicopter launches or lands (FlightOps); the F123 radar platforms while
their radar is on.

#### OptimalTargetDist 1.2.1.0

Restores: SystemGroup launch sharing works again on the beta, the same as on 261021. Each ship's grouped launchers share one launch timer per SystemGroup, and that timer uses the group's largest SharedLaunchInterval. Different groups fire independently even when their SystemName is the same: on usn_cg_bunker_hill_vls_2004, for example, the forward bank (WS1-8, including the eu_mk41_quad module) and the aft bank (WS9-16) each launch at most once per second, but both can fire in the same second. Grouped and ungrouped launchers don't affect each other, and ships never share timers. Ungrouped launchers (for example Mk141 at 5 s) keep the native name-based timing. This affects the 112 Workshop vessel/overwrite INIs and the 44 SEST_Integration INIs that use SystemGroup. One beta rule now also applies per group: a failed launch that is not a malfunction still uses up the group's interval, the same way the beta treats name-keyed launchers. The plugin's other features ran on the beta already and are unchanged: distance-preferred ammo, altitude gates, ammo policy carry-over, AdaptiveLoft and RangeCorrection.

Not restored: Nothing in this plugin stays lost. One related limit is outside this adapter: CombatWorker.dll is skipped on the beta because KinematicRangeResult changed from a class to a struct. That removes one of the two worker assemblies RangeCorrection's worker-aware path looks for. ParallelRangeProbe still loads, and RangeCorrection logged no error.

Audit: `launch-layout=1, locations=2`

PC checks:

- BepInEx/LogOutput.log contains the warning '[Beta compatibility] ADAPTED OptimalTargetDist in private cache: launch-layout=1, locations=2; original Workshop DLL and asset paths preserved.' followed by 'Loaded assembly OptimalTargetDist, Version=1.2.1.0, Culture=neutral, PublicKeyToken=null'.
- Player.log no longer contains '[OptimalTargetDist] SystemGroup launch sharing disabled; original name-based behavior retained: ' (and no 'Unrecognized launch layout: 1/1/1/4').
- Player.log contains '[OptimalTargetDist] loaded successfully.' (printed only when no OptimalTargetDist error or warning was logged first).
- Player.log has no '[ACModActivation 1.0] ...' warning for OptimalTargetDist and no '[OptimalTargetDist] Could not remove inactive launch-group hooks: ' line.
- While a mission with grouped ships loads, Player.log has no '[OptimalTargetDist] SystemGroup configuration rejected; previous/native launch sharing retained: ' line.
- Gameplay, compared with stable 261021 if possible: send usn_cg_bunker_hill_vls_2004 (Modern US Navy plus the Euromod LaunchGroups overwrite) against a large air raid and watch its VLS launches. Forward-bank launches (WS1-8, including the quad-pack WS6) are never less than 1 s apart. Aft-bank launches (WS9-16) are never less than 1 s apart. A forward and an aft launch can happen in the same second, so up to two per second ship-wide. Mk141 launchers keep their 5 s spacing. Without the adapter, all eu_mk41 cells shared one 1 s timer ship-wide and the quad-pack fired on its own timer.
- Optional, with weapon failures enabled in options: after a failed launch that is not a malfunction, the next launch in the same bank waits for the bank interval.

#### ParallelRangeProbe 0.12.0

Restores: On the beta, ParallelRangeProbe's WorkerExpansion module starts again and behaves as it did on 261021. Worker threads pre-compute radar horizon and radar detection-range results and AI engagement-priority scores, and those results are only used after the plugin checks them against the native game. Unit behaviour is unchanged; the gain is less main-thread CPU in busy radar and AI engagements. The Contacts module (batched plotting-table contact jobs) was already running on the beta and still is.

Not restored: TrajectoryPreview (Prediction) stays off. On 261021 it gave cached, worker-forecast AI weapon-range estimates and the attack UI's displayed range. On the beta the game computes those natively every time. The beta changed KinematicRangeResult to a struct and moved MissileSimulator to Burst, so the plugin's stable-era kernel can never pass its own bit-exact audit. Only a Euromod port can bring it back. RangeReuse (missile datalink radar-range memoising) stays off as well, but it was already off on 261021 in this install ('Conflicting hook at Update'). None of this changes gameplay results, only CPU use.

Audit: `locations=2, radar-range-bool=1, sensor-constant-fold=1`

PC checks:

- Beta 261026: BepInEx/LogOutput.log contains exactly 'ADAPTED ParallelRangeProbe in private cache: locations=2, radar-range-bool=1, sensor-constant-fold=1; original Workshop DLL and asset paths preserved.'
- Player.log contains a '[DatalinkReuse 0.12.0] ACTIVE; Contacts=True (runtime job dependency contract); RangeReuse=False (...); Prediction=False (...)' line. RangeReuse and Prediction reading False is expected on the beta.
- Player.log, from the main menu through a full mission, has no line starting '[WorkerExpansion 0.12.0] FALLBACK:', '[WorkerExpansion 0.12.0] Sensor FALLBACK:' or '[WorkerExpansion 0.12.0] Priority FALLBACK:', and no 'Worker/native result mismatch' text. Do not look for a WorkerExpansion ACTIVE line: QuietLog suppresses it.
- In a radar-heavy mission with AI engagements (for example transitBuiltInMission), write 'status' into %USERPROFILE%\AppData\LocalLow\Triassic Games\Sea Power\Mods\ParallelRangeProbe\live\mode.request (so its write time changes), then open status.txt in the same folder. Expect AdditionalWorkers=ACTIVE, SensorState=enabled, PriorityState=enabled, SensorWorkerHits, SensorAudits, PriorityWorkerHits and PriorityAudits above 0, and AdditionalWorkerIds not empty.
- Repeat the 'status' request a few minutes later: the SensorWorkerHits, SensorAudits, PriorityWorkerHits and PriorityAudits counters should have grown.
- Gameplay check: radar contacts appear and AI ships and aircraft pick and engage targets at the same ranges as without the plugin. No stutter or error dialog appears when radar-equipped units first see each other.

#### MissileControlMod 0.1.16

Restores: On the beta, MissileControlMod switches on again instead of disabling itself at startup. It brings back its own features:
- controlled vertical launch, tip-over and cold-ejection timing for the 37 rounds it configures;
- the thrust-vector-control G and turn-rate bonus, including the terminal vertical rate, for its 16 TVC rounds;
- the SS-N-26/26b Lo-Lo sea-skimming profile and the ' Lo-Lo Max Range' map ring;
- save and load of in-flight controller state;
- thruster and jet-vane effects.

Steering for every missile the plugin does not configure stays exactly native. The bridge reproduces beta's own GLimitedTurnRate bit for bit, and the plugin's EffectiveG and EffectiveRate return their input for unconfigured weapons.

Not restored: Full parity with 261021 is not restored for the staged rounds. On stable, all 37 launch-control rounds also flew with MultiStageMissiles 1.7.16 driving their stages. The beta PC runs MultiStageMissiles 1.7.17, which disables itself (BuildAltitudeNodes), so:
- booster/sustainer staging is native single-stage;
- every step MissileControlMod coordinates with MSM does nothing;
- SS-N-26/26b wait in AwaitIgnition and only hand off through 'ignition wait timeout' after about 6.25 s.

That needs the separate MSM 1.7.17 port. Beta-native changes that apply to every missile stay as the beta defines them: the collision gate, effect timing and launcher-discard handling. Rounds discarded from the launcher stay native.

Audit: `file=1, locations=2, steering-shape=1`

PC checks:

- BepInEx.log contains exactly: 'ADAPTED MissileControlMod in private cache: file=1, locations=2, steering-shape=1; original Workshop DLL and asset paths preserved.'
- Player.log contains '[MissileControlMod] loaded successfully.'
- Player.log contains none of: 'Disabled; native behavior retained', 'Competing transpiler on', 'Stage adapter disabled', 'Optional stage synchronization skipped', 'Runtime initialization failed', 'Launch control requires the verified MultiStage adapter', 'Error loading assembly' for MissileControlMod. Do not look for an '[ACModActivation 1.0] MissileControlMod: enabled; ...' line: QuietLog suppresses it.
- Fire ESSM or Aster 30 from a VLS: the round climbs vertically clear of the ship and tips over smoothly before guidance takes over. Without the plugin it pitches over at once.
- Fire CAMM or SA-N-9: cold ejection, and the motor lights after tip-over.
- Fire UGM-133A, or SS-N-26 from a submarine: native underwater ascent, then a controlled tip-over after it leaves the water.
- Fire SS-N-26 from a ship and from a submarine with MultiStageMissiles inactive: it holds after launch and hands off after about 6 s. Confirm it is no worse than native: no crash, no stall into the sea.
- With dev mode on, fire an AIM-9X: during TerminalApproach the measured 'Turn Rate' readout exceeds the native G-limited value. The ceiling is about 50.9 against 36.4 deg/s at 1,500 kt.
- Fire SS-N-26 inside 65 nm: it flies sea-skimming without the loft. With ShowLowLowRange on, the map shows the ' Lo-Lo Max Range' ring, and repeated updates do not stack several rings (beta ReplaceGizmo now calls AddGizmo).
- Save and reload during a tip-over and during terminal TVC: the flight resumes, and Player.log shows no 'Invalid saved' errors.
- With weapon failures on, a dud round from a configured launcher stays native and logs no MissileControlMod errors.
- On a stable 261021 install, BepInEx.log has no 'ADAPTED MissileControlMod' line and the plugin still logs '[MissileControlMod] loaded successfully.'.

#### BetterTacMap

Restores: On beta 261026, BetterTacMap should start completely again. All 18 Harmony patch classes and the manual same-taskforce patch apply, the Ctrl+Alt+1 to 8 hotkeys start, and the settings come from the Workshop settings.cfg, so the owner's Speed=true and EtaDisplayMode=TtgSeconds take effect. Features that come back:
- The 8 map-layer entries: Contact Info: Depth, Speed, Altitude, Distress Beacons, CPA, Contact Age and Exact Enemy Depth, plus Weapon Info: Time-To-Go. Each can be turned on and off from the menu or a hotkey, and the choice is written back to settings.cfg.
- The Sensor Coverage (Radar/Sonar) and Threat Range Circles context-menu items, next to Firing Arcs and Plot Intercept Course, which already worked.
- Clicking a unit in the selected unit's taskforce opens its context menu.
- The mod's drawings are saved in a [BetterTacMap] section of the mission .ini, are no longer written as plain [DrawingLayer] polygons, and come back on load still tied to their units.
- The Waypoint ETA button cycles through Eta, Distance and TTG, with an h m s countdown for TTG.
- The extra contact-label lines (Depth, Speed, TTG, CPA, 'Last seen ... ago') keep updating, at most about 1.5 s behind (0.5 s refresh plus the author's own 1 s cache). Today they freeze whenever the game's own label inputs stop changing.

Not restored: Three differences come from the beta itself, not the adapter:
- The extra label lines are part of the game's line 3. That line now shows only while the native CONTACT_INFO_RANGE layer is visible and the label decluttering leaves room for it, so the plugin's lines are hidden whenever the game hides line 3.
- The plugin's range rings sit on the native DRAWINGS map layer and its arc wedges on ON_MAP_AREAS. Hiding either native layer also hides the plugin's drawings.
- Same-taskforce context menus open without the beta's colour-palette preparation, which only affects colour-preset pickers.

Five things could not be tested offline and need the PC:
- the eight entries actually showing in the Map Layers menu (that part of the beta UI was not in the capture);
- the multi-line label text displaying without clipping;
- frame time;
- the real (layerNumber, name) MapLayer construction, which needs the game's language singleton;
- missions saving and loading the drawings.

Audit: `attr-load-overload=1, attr-scene-ctor=1, attr-tactical-getter=2, layer-ctor=1, layers-by-id=3, layers-by-name=1, layers-list=1, line3-refresh=1, locations=1, retype-display-state=4`

PC checks:

- Beta 261026 with SEST R6: BepInEx LogOutput.log has the warning '[Beta compatibility] ADAPTED BetterTacMap in private cache: attr-load-overload=1, attr-scene-ctor=1, attr-tactical-getter=2, layer-ctor=1, layers-by-id=3, layers-by-name=1, layers-list=1, line3-refresh=1, locations=1, retype-display-state=4; original Workshop DLL and asset paths preserved.' followed by 'Loaded assembly BetterTacMap, ...'.
- Player.log has none of these lines: '[BetterTacMap] Harmony patching failed:', '[BetterTacMap] Map layer hotkeys failed to start:', '[BetterTacMap] Failed to load settings.cfg', '... is already registered - skipping to avoid clobbering another layer.', "[BetterTacMap] Could not find UnitSelectedState.HandleUnit to patch". The plugin's '[BetterTacMap] Initializing...' and '[BetterTacMap] Initialized.' lines are suppressed (VerboseLogging is false), so their absence proves nothing.
- In a mission, open the Map Layers menu on the tactical map. It lists the 8 entries: Contact Info: Depth, Weapon Info: Time-To-Go, Contact Info: Speed, Contact Info: Altitude, Contact Info: Distress Beacons, Contact Info: CPA, Contact Info: Contact Age, Contact Info: Exact Enemy Depth. Check them on the second map too.
- Turn one entry off and on from the menu, then with Ctrl+Alt+1 to 8. Each time, the matching key under [ContactInfo] in the Workshop folder's 3768036424/settings.cfg changes, and the label lines appear or disappear.
- With CONTACT_INFO_RANGE visible: a submerged contact shows a 'Depth: ... ft' line; contacts show 'Speed: ... kt' (settings.cfg has Speed=true); an in-flight weapon with a target shows 'TTG:' counting down; with an own unit selected, a closing contact shows 'CPA: x nm in t'.
- Leave an unselected, stationary submarine or surface contact for more than 15 s without touching anything. 'Last seen: ... ago' should appear and keep counting about once a second. This is the line-3 refresh; on today's beta it freezes. Check that the lines are not clipped.
- Watch frame time with many contact labels on screen, with BetterTacMap enabled and disabled. The adapter rebuilds each shown label's line 3 every 0.5 s. Also watch for labels flickering or resizing.
- Right-click a unit: the menu shows Firing Arcs, Sensor Coverage (Radar/Sonar), Threat Range Circles and Plot Intercept Course, but not the redundant Friendly/Neutral/Hostile items. With a unit selected, clicking a unit of its taskforce opens that unit's context menu. A detected life raft within reception range gets a ring marker, and turning off 'Contact Info: Distress Beacons' removes it.
- Press the Waypoint ETA button: it cycles Eta, Distance and TTG, and TTG shows an h m s countdown (EtaDisplayMode=TtgSeconds).
- Show arcs, sensor coverage and threat circles, then save the mission. The saved .ini has a [BetterTacMap] section with DrawingN keys, and no extra Polygon or Circle entries in [DrawingLayer]. Reload: the drawings come back tied to their units and follow them. Destroying a unit removes its drawings.
- For comparison, run the same checks on stable 261021, where the unadapted Workshop DLL loads as is.

#### TestRange 0.2.3

Restores: On the beta, TestRange starts again and logs '[TestRange] loaded successfully.'. F10 > Spawn shows its 'Test Range - Missile Test' tab in place of the native Missile Test view. The nation and missile catalog fills from every active file layer. Respawn selected unit, the Missile Trails toggle and Reset filters work. Every per-unit countermeasure switch behaves as on stable: chaff and decoy launches (Nulka included), defensive jamming of incoming missiles, burn-through jamming, standoff/support noise in the combined jamming model, self-screening noise, noise-jammer status and offensive jamming. A blocked support jammer adds nothing to the hostile radar's combined noise, which is what stable got by dropping it from the jammer list. When a defence filter blocks a launcher shot, the launcher carries on as it did on stable and does not enter the beta's new failed-launch cleanup. Once a salvo can run, the defence filters (Match, Launch, Hardpoint, Gun, CIWS) and the result and SENSOR_ASSESSMENT logging work again.

Not restored: Starting a missile salvo still fails while the beta loader holds back ExtendedGuidance 0.9.7. TestRange 0.2.3 requires ExtendedGuidance's diagnostics, so Start shows 'Cannot start: ExtendedGuidance diagnostics are inactive. Enable ExtendedGuidance and restart Sea Power before testing.'. Stable behaved the same with ExtendedGuidance off, which is how the owner's only 0.2.3 stable session ran. The author's gate was deliberately left unchanged. Until ExtendedGuidance is ported to the beta and enabled, the salvo defence filters and the shot/SENSOR_ASSESSMENT result logging cannot be exercised either.

Audit: `jam-hook=1, jam-legacy=1, jam-standoff=1, launch-blocked-result=1, launch-result=1, locations=2, scan-files=1, sensor-data=1`

PC checks:

- Beta 261026, R6 build installed: BepInEx log contains exactly 'ADAPTED TestRange in private cache: jam-hook=1, jam-legacy=1, jam-standoff=1, launch-blocked-result=1, launch-result=1, locations=2, scan-files=1, sensor-data=1; original Workshop DLL and asset paths preserved.' and no 'beta rewrite audit changed' or 'Inspected beta ... changed' exception for TestRange.
- Player.log contains '[TestRange] loaded successfully.' and contains no '[TestRange] Initialization failed:' line and no '[ACModActivation 1.0]' warning naming TestRange as inactive. Do not look for '[TestRange] bereit.' or the Guard 'enabled' line: the plugin suppresses both.
- Start a mission, press F10 > Spawn: the 'Test Range - Missile Test' tab replaces the native Missile Test view. Check that the tab's backgrounds line up with the beta's longer tab strip (beta DoTestWindow has 39 tab cases, stable 36). The nation and missile lists fill with no '[TestRange] UI error:' line in Player.log; Workshop and mod missiles appear once each.
- Respawn selected unit replaces the selected unit; Missile Trails toggles between 'Missile Trails: ON' and 'Missile Trails: OFF' and trails appear and disappear; Reset filters clears the filters.
- Countermeasures, no salvo needed: with Chaff / Decoys blocked on a ship, it launches no chaff or Nulka at an incoming missile; set 'Allow all' and it launches again.
- With ECM / Jamming blocked on a ship, its jammer no longer deflects incoming missiles. Used as a standoff/support jammer covering a friendly unit, it no longer shortens the hostile radar's detection range of that unit: compare the detection range with the jammer allowed and blocked, and against the same steps on stable 261021. Other units' jamming must stay unchanged, and 'Allow all' restores the effect.
- Without ExtendedGuidance, pressing Start shows the status 'Cannot start: ExtendedGuidance diagnostics are inactive. Enable ExtendedGuidance and restart Sea Power before testing.', the same as stable with ExtendedGuidance off.
- Only once ExtendedGuidance is restored on the beta and enabled: Start shows 'Test queued.' and the salvo spawns; the Results/Log window and the automatic log record the shots and SENSOR_ASSESSMENT lines with 'estimated sensor range=... nm' (there may be more than on stable, because GetSensorRange gained a caller). With 'Only CIWS', the defender's SAM launcher holds fire against the salvo and later engages other targets normally, without sticking in its engage cycle, and CIWS engages.

#### AutomaticSAR

Restores: On beta 261026, Automatic SAR now loads and finishes starting, so it works as it did on stable 261021. The right-click menu on ships, submarines and helicopters shows 'Start automatic SAR' (it changes to 'Automatic SAR running', and clicking it again cancels) and the 'SAR setting' submenu with its three saved settings. Ships and submarines are sent to sunk vessels that still have life rafts, on routes checked for water depth with a detour when the direct line is blocked. They hold the SAR speed, and a submerged submarine keeps the author's uncapped speed rather than the beta's cavitation cap. Near the wreck they brake with full reverse, and the game's own pickup takes survivors aboard until all are rescued or the unit is full. Helicopters work the rafts one at a time: they fly a waypoint 0.5 nm past each raft, slow to about 10 kn on the approach, pick up, then return to base or loiter as set. A player's own order cancels the job: a speed order (now also through the beta's new speed path), a telegraph order, a waypoint or order change, or a helicopter altitude preset. The SAR's own speed and telegraph changes do not cancel it. Sunk wrecks are put back at their map position when the centre tile changes. Status and completion alerts appear, and rescued survivors count in the debrief through the native CSAR points.

Not restored: nothing known. VTOL (MV-22B) SAR is offered only to aircraft with OspreyMechanics' 'OspreyRig.Controller'; R6 adapts OspreyMechanics too, so it should return with it (not covered by this adapter's own checks). The SAR side's VTOL speed code is already adapted. Two known small differences remain, both from how the beta handles speed. (1) While a submarine runs its uncapped SAR speed, a player speed order of exactly the same knots is ignored by the game's SpeedState, so that order does not replace the SAR speed command. The order still cancels the SAR job. (2) Route depth samples follow a straight latitude/longitude line, as on stable. In the beta's default LCC projection, the line the ship actually sails can differ from it by up to about 1%.

Audit: `bearings=1, generic-filter=1, lerp-body=1, local-retype=2, mach-make=1, speed-interface=2, speed-kind=2, speed-make=2, speed-read=2, speed-set=3, sub-speed=1, ui-forwarder=1`

PC checks:

- Launch beta 261026 with SEST. BepInEx.log must contain '[Beta compatibility] ADAPTED AutomaticSAR in private cache: bearings=1, generic-filter=1, lerp-body=1, local-retype=2, mach-make=1, speed-interface=2, speed-kind=2, speed-make=2, speed-read=2, speed-set=3, sub-speed=1, ui-forwarder=1; original Workshop DLL and asset paths preserved.' and 'Loaded plugin Automatic SAR (local.automatic-sar)' once each. It must not contain 'SKIPPED before CLR load: AutomaticSAR.dll' or 'Error loading plugin Automatic SAR'.
- Player.log must contain '[AutomaticSAR] Loaded.' exactly once. There must be no HarmonyException, NotSupportedException, TypeLoadException, MissingMethodException or BadImageFormatException that mentions AutomaticSAR, SetSpeedCommand or SarConstantSpeed.
- In a mission with a sunk enemy ship that has life rafts, right-click a ship, a submarine and a helicopter. Each menu must show 'Start automatic SAR' and 'SAR setting' once, not duplicated.
- Ship: start SAR. It must route to the wreck and hold the SAR speed (the speed panel shows a constant-knots order). Near the wreck Player.log must show '[AutomaticSAR] <ship> began full-reverse braking at <x> nm from <wreck>.' Survivors must come aboard, and the SAR alert and a '[AutomaticSAR] <unit>: <status>' line must follow when the job completes or the unit is full.
- Submerged submarine: the same rescue. Its speed must stay at the SAR value rather than dropping to the cavitation cap while it is submerged.
- Helicopter: start SAR. It must fly to each raft in turn, slow to about 10 kn on the final 0.3 nm, pick up, then return to base or loiter according to the 'SAR setting' Completion choice.
- During an active ship or submarine job, move the speed slider or press a speed button. Player.log must show '[AutomaticSAR] Automatic SAR cancelled for <unit>.' and the menu must return to 'Start automatic SAR'. Repeat with a telegraph button, a new waypoint, and an altitude preset on a helicopter job. Each must cancel. The SAR's own speed change and braking must not log a cancel.
- Pan the camera far enough to change the centre tile (or let the player unit cross tiles). A sunk wreck must stay at its map position.
- End the mission. The debrief must show the rescued survivors with the CSAR points.
- MV-22B, with OspreyMechanics adapted in R6: right-click an Osprey; the SAR items should be offered and a VTOL SAR run should hover over each raft.

#### OspreyMechanics 1.1.45

R16 note: the text below is the 261026 record for OspreyMechanics 1.1.45 and OspreyDeckOps 1.1.36, kept as written; its audit and log strings do not apply to 261123. On 261123 OspreyMechanics 1.1.46 adapts with audit `hover-fuel=1` and OspreyDeckOps 1.1.37 with audit `loadouts-lookup=1` (its `Utils.GetLoadouts` lookup); see the MV-22 Deck Operations paragraph in the R16 section at the top.

Restores: On beta Build 261026 the MV-22B, JGSDF MV-22B and SV-22 should behave as they did on stable Build 261021:
- Full V-22 model rig: nacelle tilt, rotors and rotor-blur discs, blade and wing fold, gear and doors, cabin doors and rear ramp.
- Engine-audio gating and the elevator hold during the fold.
- The hover flight model (vertical climb and descent, level zero-speed hover, sea floor).
- Hover and Slow SAR items in the MV-22 speed menu.
- Terminal auto-hover with braking and position hold at the last waypoint of a non-loop transport route. A player speed change during the approach releases it.
- Cruise-climb limit.
- SV-22 continuous dipping-sonar tasks: approach, hover at about 35 ft, deploy, listen, retrieve, then the previous speed and altitude are restored. Player speed or altitude commands cancel the task.
- Mk 54 and SSQ-53G/62F stores leave from the aft ramp.
- Empty, Transport and Ferry loadouts with capacities 0/32/0.
- OspreyDeckOps deck operations: launch-point and helipad wait, ready-up times, the USS Wasp RecoveryPoint3 to Elevator1 route repair, engine stop before the elevator.

Not restored: No feature is known to stay lost. Small differences from stable that remain:
- If another game system re-issues exactly the plugin's own speed request without passing through the plugin's two hooks' checks, the plugin keeps ownership. The speed is identical either way.
- Formation aircraft now go through SetSpeedCommand every fixed update on the beta, so the plugin's hooks run for them too. A dipping SV-22 inside a formation would log 'native speed refresh' trace lines.
- A Mach or telegraph speed captured as the dipping resume speed records its demanded knots at capture time. The request itself is restored exactly.
- While the hover prefix skips native FixedWingFlightPhysics.OnFixedUpdate, the beta's new G-force and turn-rate state is not updated. Stable skipped the same function.
- The beta changed the waypoint distance metric. Plugin braking and native arrival both use it, so they agree.

Audit: `hook-argument=2, hook-load=4, speed-field=2, speed-knots=2, speed-local=1, speed-make=5, speed-read=6, speed-set=5, speed-snapshot=1, speed-target=2`

PC checks:

- BepInEx/LogOutput.log shows '[Warning:AnchorChain] [Beta compatibility] ADAPTED OspreyMechanics in private cache: hook-argument=2, hook-load=4, speed-field=2, speed-knots=2, speed-local=1, speed-make=5, speed-read=6, speed-set=5, speed-snapshot=1, speed-target=2; original Workshop DLL and asset paths preserved.'
- The log has no '[Beta compatibility] SKIPPED' line naming OspreyMechanics.dll or OspreyDeckOps.dll, and no 'Error loading assembly at path' line for either.
- Exactly one '[Info   :AnchorChain] Loaded assembly OspreyMechanics, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null' line, and one 'Loaded assembly OspreyDeckOps, ...' line.
- '[Info   :OspreyMechanics] Compatible game clock: missionElapsedTime (double)' and '[Info   :OspreyMechanics] V-22 rig 1.1.45 ready; SV-22 sonar deployment checks actual hover attitude ...' both appear.
- '[Info   :AnchorChain] Loaded plugin MV-22 Source Mechanics (local.mv22.source.mechanics)' and '[Info   :AnchorChain] Loaded plugin MV-22 Deck Operations (local.mv22.deckops)' both appear, and there is no 'Skipping mod "MV-22 Deck Operations"' line.
- Player.log shows '[MV-22 Deck Operations] 1.1.36 loaded; shared cached identity lookup; deck routing and native armed loadouts preserved.' and no '[MV-22 Deck Operations] Patches disabled:' line.
- No '[Error  :OspreyMechanics]' line, and no AmbiguousMatchException, 'Null method for local.mv22.source.mechanics', BadImageFormatException or MissingMethodException naming OspreyRig or SetSpeedCommand.
- Mission with an MV-22B and an SV-22 on an LHD/LHA: on deck the wings and blades unfold and the nacelles go vertical. The aircraft takes off vertically, retracts its gear and converts to cruise. Rotor discs are visible.
- The MV-22 speed menu lists Hover and Slow SAR. Hover gives 0 kt with the aircraft level and holding altitude.
- Give an MV-22 a non-loop transport route. Near the last waypoint the log shows 'Terminal auto-hover <unit>: braking toward last waypoint at ...' and then 'Terminal auto-hover <unit>: arrived; commanded hover, waypoints=...'. The aircraft hovers and holds position.
- Repeat the route and change the speed with the slider during the approach. The log shows 'Terminal auto-hover <unit>: cancelled (speed command changed during approach); ...' and the aircraft keeps the player's speed. This tests the ownership bridge.
- SV-22 dipping waypoints: the log shows 'SV-22 dipping sonar <unit>: sonar task started; listening interval=...', then 'hover established; deploying at ...', 'probe underwater; listening', 'listening ended; retrieving' and 'probe stowed; sonar task completed'. Afterwards the aircraft returns to the speed and altitude it had before the task. This tests the snapshot bridge.
- During an SV-22 dip, move the speed slider. The log shows 'SV-22 dipping sonar <unit>: cancelled; native retrieval requested (player speed command: ...)' and the probe is retrieved.
- Mk 54 and SSQ buoys leave from the aft ramp. The loadout list shows Empty, Transport and Ferry, and transport capacity is 0, 32 and 0.
- On recovery the wings fold before the elevator, and the Wasp RecoveryPoint3 to Elevator1 route works. While hovering, watch for stale G or turn-rate readouts.

## R5: Weapon Launcher Effects, SubModel Stabilization, Pop-Out Windows 1.1.3

Built on 5 November 2026 from the owner's 3 November 23:09 capture. That
capture still holds R3 (`SEST.RuntimeFixes.dll` a0fb4279): the R4 repair had
not been run, so R5's repair accepts an installed R1, R2, R3 or R4. Runtime
1.5.3 beta and UI 1.4.4 beta are R4's sources with the Pop-Out pin moved; the
loader gains two adapters for Euromod's Anchor Chain Expansion Pack
(Workshop 3784474738); the bootstrap and Identify shim are unchanged R4
sources.

- **Pop-Out Windows 1.1.3.** The PC has Pop-Out Windows 1.1.3 (`5709ed68`);
  R4 pinned 1.1.1 (`9be4003d`), so in the 3 November session the Contacts,
  formation and compass bridges logged `Uninspected assembly: SeaPowerPopOut`
  and stayed off. The eleven members the bridges bind (`PopOutScreen`'s
  `Instance`, `DisplayAvailable`, `root`, `host`, `windows`, `hint`,
  `HostOpening`, `Decorate`, `Move`, `Place`, `Open`, `Remember`,
  `UpdateScreen`, `Flatten`, `FindButtonsPanel`) have identical IL in both
  builds. 1.1.3 changes window snapping, geometry and the settings panels,
  adds a popup-tracking method, and gives popped-out windows its settings
  gear and look when they load. R5 pins 1.1.3.
- **WeaponLauncherEffects 1.0.18** (`e79113f4`). Its Harmony `TargetMethod`s
  look up `WeaponContainer.launch` and `LaunchFromMagazine` by their stable
  parameter lists; the beta appended `bool failedLaunch = false` to both, so
  the lookups return null and HarmonyX stops `PatchAll` after the first two
  patch classes. Those two had already suppressed the game's own launch
  smoke and dust on the six mapped systems (Mk 41, Mk 41 quad, SA-N-9, Mk 35,
  ExLS, ExLS quad), so on the beta those launchers fired with no launch
  effect at all. The adapter routes both lookups through
  `BetaCompatibilityCalls.LauncherEffectsMethod`, which appends the flag for
  exactly those two stable lists, and gates the author's launch postfix on
  the beta's launch result, as the author's magazine postfix already is, so
  a failed launch spawns nothing. Audit: `launch-reflection=2,
  launch-result=1, locations=2`.
- **SubModelStabilization 1.1.2** (`09f6ec0e`). Its postfix on
  `VesselLoader.loadShipFromInternalResources` looks up the stable
  ten-parameter method that returned `VesselParameters`; the beta's method is
  void and takes the caller's `VesselParameters vp` first. The adapter routes
  the lookup through `BetaCompatibilityCalls.StabilizationMethod`, which
  prepends `VesselParameters` for exactly that list, and renames the
  postfix's `__result` parameter to `vp`, which HarmonyX binds by name to the
  same object at the same point. It restores the stabilised radar platforms
  and flight-deck horizon bars on the 26 configured vessels (German F123 and
  K130, the Modern US Navy Burkes, the Korean LPH, Dutch, Chilean and Indian
  hulls). Audit: `locations=2, result-argument=1, target-method=1`.

Both adapters are pinned to the captured author hashes and to the beta's
game hash, assert the beta signatures they rely on before any rewrite, and
leave the Workshop files byte-identical; a new author DLL loads as its author
wrote it. `tests/BetaApiTests.cs` checks the private images, the bridges
against the real beta methods and the name binding of every adapted patch
parameter, by reflection only.

Not in R5. The other author plugins that stop on the beta stay as R4 left
them, each reporting its own failure and leaving the game's behaviour in
place: MissileControlMod (steering-limit transpiler pattern now inside
`WeaponBase.GLimitedTurnRate`), MultiStageMissiles (`MissileSimulator.BuildAltitudeNodes`
now takes the beta's native flyout buffers), OptimalTargetDist's launch
sharing (launch layout 1/1/1/4; its name-based logic still runs), TestRange
(`SeaPower.ECM.CombinedJamUnit` is gone), BetterTacMap and UiWorkerProbe
(`GizmoLayerManager` is now a static catalogue; the layers live in
`MapDisplayState.Tactical`) and parts of ParallelRangeProbe. ExtendedGuidance
0.9.7, AutomaticSAR and OspreyMechanics stay held back before load. CombatWorker
0.2.0 stays held back too, and nothing is lost by it: it only moved the
game's own range arithmetic onto worker threads with bit-exact audits, it was
already off on the stable build through its own conflict check with
SecondThrustMod, and the beta computes those ranges in parallel itself
(`KinematicRangeBatch`). None of the nine self-stopping plugins had a new
build in the 3 November capture, and none of the authors publishes source;
the fixes for WeaponLauncherEffects and SubModelStabilization are a few
lines each and are worth reporting to the Euromod team.

## R4: version watermark, the beta's #!extend scan, cost item rows

Built on 3 November 2026 from the 2 November 22:26 capture, which recorded
R3 playing its first campaign mission. Runtime 1.5.2 beta; the loader,
bootstrap, UI 1.4.3 beta and Identify shim are R3's sources rebuilt with the
same compiler as the Runtime (see the build section). GPT had described these
three fixes on 2 November but its R4 build was never delivered; this is a new
implementation from the same evidence, and `beta/r4-20261103` is the R4
baseline for the next PC test.

- **Version watermark.** `SeaPower.VersionWatermark.OnStart` keeps its text
  active whenever `SteamApps.GetCurrentBetaName` succeeds, whatever the
  player's `[Debug] ShowVersionWatermark` option says; only the game's own
  config.ini could turn it off. `runtime/VersionWatermark.cs` postfixes
  `OnStart` and deactivates that one object, and deactivates any instance
  that started before the plugin loaded. `HideVersionWatermark=0` in
  `plugins/sest_runtime.ini` keeps it; the key defaults to on when missing.
- **The beta ignores every Workshop `#!extend` file.** Read from the IL of
  Build 261026: `FileManager.Directories` is built lazily, and when a BepInEx
  plugin reads it before SteamManager has initialised (Anchor Chain's
  preloader does, to find the chainloader; the SEST bootstrap probe does
  too) it holds the game's own three folders. `FileManager.OnStart` rebuilds
  the list, but every `SearchDirectory` it constructs opens its `_info.ini`
  through `IniHandler.open`, whose one-shot `ScanForModifierFiles` then runs
  against the stale list, because the rebuilt list is published only after
  all directories exist. Nothing rescans until the Mod Manager's Apply, so
  SEST's cost catalogs, the 129 Cross-Deck stubs and the Collection and
  Allied Fixes extends never applied in the 2 November session. That is why
  `[WeaponCosts] Missing WeaponCosts: sest_agr-30 (ASM)` and the Runtime's
  `no reference-year price` both appear although the published item's
  `sest_weapon_costs.ini` carries the section. `runtime/ModifierRegistry.cs`
  checks the registry for the pack's own modifier files once the Workshop
  folders are registered and, only when none is there, does what Apply does:
  `invalidateModifierRegistry`, a rescan, then `invalidateCache`. It logs the
  counts before and after. `ModifierRegistry=0` turns it off.
- **Cost rows.** `CombatPrices` now also reads `sest_weapon_costs.ini`,
  `sest_vessel_costs.ini` and `sest_aircraft_costs.ini` by their own names
  and uses them for a section the merged catalog lacks; the merged catalog
  still wins where it has the section. Every price records its source. The
  campaign window lists each expended round per mission, and the live window
  lists them under the categories: quantity, unit price, line total and the
  catalog section or unit file the price came from, sorted by line total.
  Saved quantity records are not changed. `tests/CostRowsTests.cs` covers the
  fallback, precedence, sources and rows against in-memory catalogs, and the
  shared catalogue cache test now measures the catalogue reads per build.

Checked but not changed: the MQ-4C Triton's `AN/ZPY-3` (430 km, Gain 60,
900 kW, `RadarsActive=True` in the missions that place it) is identical on
both builds, and no vanilla radar changed between the two exports; what did
change is the game's horizon and look-down geometry (`SensorSystem.IsInLookDown`
now uses a curvature-aware dip with a 4/3 radar Earth radius, and `GetRange`,
`RangeReaches` and `Radar.IsDetectableTarget_Conditional` are new), so any
range difference is the beta's code, to be compared in game on both builds.
Not done: the clipped tab borders (the small header crop shows the overhang;
a full view of the affected window and its display scaling are needed) and ports of
the author plugins that stop on beta APIs; their failures are their own
validations refusing changed native signatures (`MissileControlMod` steering
limits 0/0/2, `MultiStageMissiles` `MissileSimulator.BuildAltitudeNodes`,
`OptimalTargetDist` launch layout 1/1/1/4, `TestRange`
`SeaPower.ECM.CombinedJamUnit`, `UiWorkerProbe` and `BetterTacMap`
`GizmoLayerManager.Instance`, `SubModelStabilization` and
`WeaponLauncherEffects` null target methods), which an adapter cannot supply.

The repair script now replaces all five candidate files and accepts the
installed R1, R2 or R3 set as a whole; `Restore-Previous-SEST.cmd` still
restores the original backups.

For the follow-up PC capture, `tools/capture-r4-results.ps1` reuses the game
folder in the installed beta journal and also includes its Workshop library
alongside Steam's discovered libraries. The read-only collector includes SEST's
saved quantity history and installed cost catalogues, matching Global Hawk/Triton
aircraft definitions, and the layered sensor definitions. Campaign save files
are excluded. The capture fixture checks journal selection, multiple libraries,
redaction and byte-identical source files. Runtime and plugin testing still uses
the R4 payload above.

## R3: campaign menu and scenario errors

The 2 November 00:50 capture verifies the R2 scenario can initialize, but its
previous log records the Campaign menu failing at
`FileManager.GetDirectories(string)`. Its current log records the two screenshot
errors: Enhanced Decoy requires a label on the contact constructor's `ret`, and
Sub Ammunition calls the removed three-argument `Utils.openIniFile`. The latter
fails during weapon cloning and reaches `ObjectsManager.DestroyFailedUnit`;
loading a scenario therefore did not mean its complete roster loaded correctly.

R3 creates private compatibility images for the exact captured Dynamic Campaign
0.25.0.1, Enhanced Decoy, Sub Ammunition, Second Thrust and Identify DLL hashes.
The author files stay byte identical. All active direct native method/field
operands in those images are resolved against the captured beta metadata; this
also finds downstream errors before a PC test reaches them.

- Campaign directory/file enumeration adds beta's actual optional `LayerKind.All`
  argument. The other inspected optional arguments for mission unload, reaction
  acquisition and ASW attacks are appended from native metadata. Branch/EH entry
  targets retain the argument insertions; short branches are expanded safely.
- Campaign mission-path reads use the new public getter. Writes use
  `Globals.OpenMission`, respecting beta's mission mounts and private setter.
  Its one constant-speed creation/command pair uses beta `SpeedRequest.Knots`.
  Legacy secondary-side reads look up AI `Taskforce3` in registered side relations;
  the optional capability checks resolve the concrete bridges and new ASW signature.
- Campaign/Identify/Decoy map-style getters use beta's named `MapColor`, `MapBrush`
  and `MapValue` APIs. Decoy target-line styling selects the allied weapon palette
  key, and its old vehicle view-model lookup finds the existing view-model in the
  main/second map's known-unit collections; it never creates extra view-models.
- Enhanced Decoy's original contact transpiler now branches to the native
  `_sources.Add(this)` epilogue, preserving beta's registration. It uses the real
  merge label, so the original one-argument validation and transpiler remain usable.
- Sub Ammunition/Second Thrust use the four-argument full-path INI reader with
  `forceDisk=false`. Sub Ammunition's file lookup keeps the actual old first-match
  behavior (the former ignorePath comparison had no effect). Its positional
  offsets use beta's grid-frame `OffsetByGridVector`. The two captured Sub Ammunition
  DLLs have the same plugin identity; when both are present, only the canonical
  Workshop-named image enters the CLR. No duplicate file is deleted.
- Identify retains the R2 geometry/data redirection and skips unassigned-taskforce
  units during its enemy-hail scan, before calling the unsafe native property.

The upgrade accepts the reviewed R1/R2 loader/shim pairs and checks the original
restore journal against installed bytes. Its copy-failure rollback preserves the
old pair and leaves activation disabled. Runtime, UI, bootstrap and content bytes
are unchanged. **Full pre-beta parity remains unfinished:** the R2 quarantines
below and other captured author-plugin startup failures still need ports. Managed
API/IL/fixture checks do not verify campaign progression, decoy simulation or Unity
rendering; the author's complete `Hooks.Validate` also needs initialized Unity.

For the installed candidate, extract the R3 ZIP to a fresh folder and run
`Repair-Beta-Startup.cmd` with the game closed. Open Campaigns, start/continue the
failing campaign and test entering/leaving a battle, then repeat the standalone
scenario and check its roster. Quit and run `Capture-Repair-Results.cmd`.

## R2: captured mission-load failure and repair

The 1 November 23:37 PC capture reached plugin activation and installed the SEST
Runtime/UI hooks. Mission loading then stopped at
`Unity.Entities.TypeManager.GetTypesDerivedFrom` while recreating the plotting
world: `ExtendedGuidance.Runtime/RangeEntry.Value` encodes
`SensorSystem.SensorDistanceData` as a reference type, but beta defines a value
type. This is a confirmed managed mission-load blocker; the logs do not include
a native crash dump. Identify's missing `GeoPosition.CourseTo` also logged 15,081
failures in that capture.

R2 prepares assemblies **before** `Assembly.LoadFile`: it rejects that known
Extended Guidance image and checks native field layouts in other plugin images.
It also withholds the captured Automatic SAR and Osprey Mechanics images after
confirmed patch failures, plus dependent Osprey Deck Ops. Non-plugin dependency
DLLs are left to normal resolution instead of explicitly loading duplicate
Harmony/Cecil libraries. These features still need ports; full pre-beta parity
is not claimed.

For the pinned Identify image, the loader rewrites its ten CourseTo operands to
beta's same-signature `HeadingToPosition`. Two Assembly.Location accessors route
to the original Workshop path. The adapted image lives under BepInEx config;
the author DLL remains byte identical. The data-path shim verifies the original
Workshop source through the loader's source-path mapping. A real no-jobs ramming
tick now JITs/returns in the managed regression; north/east/date-line bearings and
metadata discovery across the captured mod set are checked separately.

`Repair-SEST-Beta-Startup.ps1` upgrades the already enabled first candidate. It
disables activation first, backs up the current pair, changes only the loader
and data shim, and updates installed hashes in the original restore journal.
It keeps that journal's original backups and restores the prior pair with
activation disabled if any repair copy fails. Runtime/UI bytes are unchanged.
For a fresh install or a restored candidate use the normal Stage/Enable flow.

## Implementation

- **Runtime 1.5.1 Beta:** complete reconstructed 1.5.0 implementation, including
  native F11 cost windows, campaign/last-game history, three-row debrief,
  preparation map and restart cleanup, inventories, terrain/towed-sonar guards,
  Contacts and Formation pop-out bridges. Beta changes `Globals.currentMissionFilePath`
  into a property; the F11 binding now uses its inspected static getter. Native
  game and Noesis hashes remain exact checks for the captured beta pair.
- **UI Follow-up 1.4.3 Beta:** retains 1.4.2's input, layout, catalogue cache and
  performance fixes; paired to the newly built Runtime hash. Pop-Out Windows
  1.1.1 is inspected and pinned. UI entry runs after the Runtime entry.
- **Identify Data Paths 1.1.0:** runs before Identify Expanded 3.420.6967 and after
  the paired Runtime. Redirects its `ModDir`/`RootDir` to
  `%LOCALAPPDATA%\SEST\IdentifyExpanded`, while preserving `StreamingAssets`'s
  original meaning. The installer backs up and migrates the formerly active
  local folder and removes only its load-order row. Audio/settings are retained;
  the Workshop DLL is unchanged. Deleting the local folder alone would let the
  Workshop plugin recreate it.
- **Bounded AnchorChain 1.1 fork:** preserves assembly identity and upstream API;
  each plugin is attempted once, failures are removed from the pending set, and
  a stalled dependency plan terminates. The scheduling implementation is tested
  directly with failed and blocked plugins.
- **Bootstrap 0.3.0:** waits for inherited FileManager readiness and Workshop
  registration. Staging remains inactive. A fresh per-installation token and
  successful menu-probe receipt are required before the installer can enable it.
  The obsolete PR #53 bootstrap is not used. Original preloader and Workshop
  AnchorChain files are left intact.

## Source provenance

The original Runtime 1.5.0 project has not been recovered. `runtime/` is a new
fork of its decompiled inspection reference, not a claim to have recovered that
project or to reproduce its exact binary. Its baseline is the owner's captured
`7ba6d6d9c58b6c3db31d731e951ed7ea3979925bdff054c9b92482dbe69c9986`.
All 314 declared type/method contracts across 40 non-generated types are retained.
Policy and saved history/inventories are compared directly with that captured
binary; the old 1.2 source is not substituted. Stable pack binaries remain in
`integration/runtime-fixes` and `integration/ui-followup`.

`ui/` starts from the captured 1.4.2 source. The separate beta build generates one
Runtime hash pin shared by the UI modules and Identify shim. Compile against the
complete beta capture's Mono profile: a separate netstandard compiler facade
cannot resolve Harmony's `mscorlib` Emit.Label reference. No game, Noesis, Unity,
BepInEx, original author DLL or compile-time stub belongs in the deliverable.
The AnchorChain fork retains its MIT license.

## Build and validation

With PowerShell 7.4 alone, using the Roslyn compiler it ships (C# 12):

```sh
pwsh -NoProfile -File integration/beta-feature-parity/build-roslyn.ps1 \
  -Capture /path/to/extracted-beta-capture -Output /path/to/separate-candidate-output
```

That is the same build as build.py (same checks, sources, generated files
and switches) without a .NET SDK; the receipt names the compiler. R3's sources
rebuilt this way are IL-identical to R3's payload in every Runtime, loader
and bootstrap method; only the UI and shim pins differ, as they hash the
Runtime. A capture taken after a candidate was installed holds that candidate
in the Workshop folder; both scripts then take the preserved 1.5.0 from
`integration/runtime-fixes` for the provenance and parity checks.

With a .NET 8 host and Roslyn 4.12:

```sh
python integration/beta-feature-parity/build.py \
  --capture /path/to/extracted-beta-capture \
  --dotnet /path/to/dotnet8/dotnet \
  --compiler /path/to/roslyn-4.12/tasks/netcore/bincore/csc.dll \
  --output /path/to/separate-candidate-output
```

The build checks captured reference hashes and writes a receipt with source,
compiler and output hashes. It never installs a file in the game or Workshop.
Managed test executables run with Mono, captured BepInEx dependencies and Unity
managed reference DLLs. Installer fixtures run with PowerShell 7.4.6, using copies
of the real captured beta DLLs; Windows PowerShell 5.1/game execution still needs
the PC test below. The uploaded capture itself ran under PowerShell 5.1.

Validation covers numerical policy/history parity, price-factory/cache behavior,
Native/Noesis/tracker bindings, actual beta sonar and Contacts IL rewrites,
current Pop-Out interfaces, real Identify getter detours, loader failure ordering,
installer staging/nonce checks/data migration/rollback, and unchanged source hashes
for game, author files, campaigns and saves. These checks are not Unity gameplay.

## PC test sequence

Keep Steam on beta and close the game before every script.

1. Extract the candidate ZIP into Downloads and run `1-Stage-Beta.cmd`.
2. Launch beta to the main menu, wait about 10 seconds, then quit. No plugin
   chain is enabled in this probe. If no receipt appears, run the capture script.
3. Run `2-Enable-Beta.cmd`. It verifies the probe, migrates Identify data and
   enables the bounded loader for the next launch.
4. Launch beta. Confirm only Workshop Identify Expanded is listed; test F11
   costs/history, debrief, preparation and a second mission, Contacts keys and
   pop-out/return, Formation pop-out/return, and camera compass behavior.
5. Quit and run `3-Capture-Test-Results.cmd`, then provide its ZIP for review.

`Restore-Previous-SEST.cmd` restores the backed-up code pair, removes added code,
and restores the former local folder. Migrated/new data outside the game remains
available. Settings restore byte for byte if unchanged since Enable; subsequent
user edits are preserved. Backups remain under
`%LOCALAPPDATA%\SEST\BetaCompatibility\backups`.

In-game launch, rendering, second-monitor behavior and campaign progression remain
unverified until this PC test. This candidate is not a published Steam update.

R12 world operations follow-up: Runtime 1.6.1 / UI 1.4.11. F11 Overview reads
the live rank definitions, next renown threshold, recruitment unlock counts
and offered/active Admiralty rewards. It never grants or modifies rewards.
Global Maritime Operations 2028 adds eight command stages and reviewed public
airfield locations in the data pack. New campaign required for the full layout.

R12 map-cost and opening-brief follow-up: Runtime 1.6.2 / UI 1.4.12.
The strategic map uses CampaignView.Instance and its named WindowHost,
not the tactical mission RootControl or the linear Task Force menu.
Combat Costs beside Economy and F11 open Cumulative Combat Costs.
The world opening paper uses concise sections and wrapped body text;
other DCM briefings and the native close/guide commands are retained.
# R12 ribbon expansion - 10 November 2026

Runtime 1.6.3 / UI 1.4.13 adds 25 fictional world service awards, including
accepted/completed Admiralty duties, campaign-day and theatre milestones.
The existing v1 service ledger and all old award IDs are retained. Failed,
cancelled, unaccepted, moot and other-side orders cannot earn task ribbons.
Task evidence does not inflate manual-battle counts or USD history.

Authored campaigns add eight operation ribbons and six real-award
representations. Southern Watch and Southern Reach retain Australian defaults
and offer US commander nationality at native onboarding. National grants use
the captured native pipe/comma grammar and the commander's committed nation.
The native debrief requires mission completion and the required result before
granting its mission awards. All real-award citations explain their fictional
scenario qualification; they are separate from world battle-count awards.

Check F11 Service scroll/progress, completed convoy/shadow/route assignments,
native campaign ribbon racks/citations and both commander nationalities. Keep
the previously accepted opening brief, Combat Costs sidebar and direct F11.
