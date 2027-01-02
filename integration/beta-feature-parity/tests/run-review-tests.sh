#!/usr/bin/env bash
# The review step for an author update. Runs every managed test that binds
# another author's mod against one capture: Dynamic Campaign Mod (the GCO
# features of SEST Runtime Fixes and UI Follow-up), R.A.T.S. Pop-Out Windows
# and Group Manager (pop-out bridge, Contacts surface, Formation UI, compass,
# Strike F8 window), Contact Log, Combat Cost Tracker, Identify Expanded and
# R.A.T.S. Topographic Map with Rigging (topo on the planning maps and on the
# mission editor's globe; its cursor height box, Dynamic Campaign Mod's weather
# readout and MNO's own cursor notes kept off each other); the pilot rest memo
# for crewed squadrons only (DCM's worn-out trigger); aircraft that have fired coming
# into a battle with what they have left; launchers that share missiles, saved ship loadouts and own aircraft loadouts; runways put out in a battle
# on the report's front page and on the campaign map; the BASES list of the campaign's bottom bar; missiles dropped in pallets
# in DCM's strikes, stealth aircraft in them and the words of their reports, medals in MNO's campaigns, GCO's newspapers, missiles in flight moving on by a battle's time, decoys without a warhead, the campaign clock running on by a battle's time; a campaign strike flying through a battle fought on its way; the GCO features that meet at a battle's end and in a save, all on at once; command of friendly forces
# in GCO battles; the sorting and the years of GCO's unit lists; GCO's ship
# prices and the points for ships at the start of a Career; GCO's fixed fleet
# (the fleet ledger, no warships built, the enemy's groups from his reserve); allied
# bases earned by jobs for the host nation in a Career (every such start); GCO's land war
# from both sides (reinforcement days, the player's next division, its port, the
# Land war page); MNO Ground War from both sides (its rules, an order, a battle for
# a place and a bridge through a saved game); GCO's tutorial, every lesson played through; and MNO's
# METOC, Tacview additions, patch census, the F11 cost board, mission end choice, airfields' own
# aircraft in campaign mission planning, landings and airlift in GCO, UNREP handoff,
# ini save fix, terrain lookup, the straits' and canals' terrain, ship routes and turns in battles, missile range answers for like shots, repeated work of the J-15, J-16, carrier, Z-20 and AC-130 mods, unfired weapons left alone, the clock of slow battles, missiles in flight told by their side's picture, the MQ-25 Stingray mod's
# wheel scripts on the Stingray only, popped-out windows no larger than their monitor, MNO's own Formation Manager layout, the see-through setting of every window, the UI plugin's start without Contact Log, the B-21 lights option, load order entry in the Mod Manager, loadout merge, unit rules, the mission editor's date, world
# places and places by zoom, moving zoned weather (mission weather fronts, the sensors that see
# them and the tactical map's layer), weather placed in the mission editor (WX
# map symbols), the mission editor's own sea ice and weather and its hangar lists, gridded weather data sets and the sensors' weather in DCM
# battles, weather for infrared seekers and sonars against the game, MNO's own
# contacts window, strike planner and map tools, resupply at sea from the
# right-click menu, the mouse wheel in menus, and the
# MNO Gallery from the campaign's Encyclopedia entry and the menus before a battle, the player's own loadouts on its pages,
# a citation opened from DCM's Service Record over it,
# the commander's face in the game's Task Force campaigns, and loading screens by the player's nation.
# A Dynamic Campaign Mod version that is not on the list can be reviewed too:
# its features decide for themselves (runtime/DcmFit.cs), and those that stand
# down fail their tests here with the reason. tools/dcm_contracts.py gives the
# same verdict in a second.
# When it passes for a new image, its SHA-256 goes into data/dcm-images.json
# or data/author-images.json (tools/sync_game_builds.py writes both into the
# plugins; for DCM run tools/dcm_contracts.py --write first), and the features
# run on it.
#
#   integration/beta-feature-parity/tests/run-review-tests.sh <scratch folder> <references folder> [DynamicCampaignMod.dll]
#
# The references folder is an extracted capture's references/ folder. The DCM
# image defaults to the capture's own (workshop/library-1/3813157776). The
# plugins are built from the repository's sources into the scratch folder, as
# integration/mno-loader/tests/run-tests.sh builds the fork flavour; nothing
# in the repository, the game or the Workshop changes. DCM's own data comes
# from mods-source/3813157776, as in verify.py.
set -uo pipefail
if [ $# -lt 2 ]; then echo "usage: $0 <scratch folder> <references folder> [DynamicCampaignMod.dll]" >&2; exit 2; fi
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
beta=$(cd "$here/.." && pwd)
root=$(cd "$beta/../.." && pwd)
mkdir -p "$1"; work=$(cd "$1" && pwd)
refs=$(cd "$2" && pwd)
managed="$refs/managed"; core="$refs/bepinex/core"; plugins="$refs/bepinex/plugins"; workshop="$refs/workshop/library-1"
dcm=$(readlink -f "${3:-$workshop/3813157776/DynamicCampaignMod.dll}")
case "$work/" in "$root/"*|"$refs/"*) echo "Choose a scratch folder outside the repository and the capture." >&2; exit 2;; esac
sdk=$(dotnet --list-sdks | awk '$1 ~ /^([89]|[1-9][0-9])\./ { v = $1; p = $2 } END { gsub(/[\[\]]/, "", p); if (v != "") print p "/" v }')
csc() { dotnet "$sdk/Roslyn/bincore/csc.dll" "$@"; }
set -e

# FLAT: every managed and BepInEx DLL in one folder (the tests' native path).
# DEPS: the same without the base class library, for MONO_PATH.
flat="$work/flat"; deps="$work/deps"; fork="$work/fork"; out="$work/out"
mkdir -p "$flat" "$deps" "$fork/generated" "$out/generated"
for f in "$managed"/*.dll "$core"/*.dll "$plugins/AnchorChain.Preloader.dll"; do
    ln -sf "$f" "$flat/"
    case "$(basename "$f")" in mscorlib.dll|netstandard.dll|System.dll|System.*.dll|Mono.Security.dll|Microsoft.Win32.Registry.dll) ;; *) ln -sf "$f" "$deps/";; esac
done
refargs=()
for n in mscorlib netstandard System System.Core System.Xml System.Numerics Seapower-Scripts Noesis.NoesisGUI UniRx UnityEngine \
    UnityEngine.CoreModule UnityEngine.IMGUIModule UnityEngine.InputLegacyModule UnityEngine.ParticleSystemModule Unity.Entities Unity.Collections Unity.Mathematics; do refargs+=("-r:$managed/$n.dll"); done
refargs+=("-r:$core/0Harmony.dll" "-r:$core/BepInEx.dll" "-r:$core/Mono.Cecil.dll" "-r:$plugins/AnchorChain.Preloader.dll")
switches=(-nostdlib -noconfig -deterministic -optimize+ -langversion:12 -platform:anycpu -nologo -warn:0)

printf 'global using System;\nglobal using System.IO;\nglobal using System.Linq;\nglobal using System.Collections.Generic;\n' > "$fork/generated/GlobalUsings.cs"
printf '[assembly:System.Reflection.AssemblyVersion("1.1.0.0")]\n[assembly:System.Reflection.AssemblyFileVersion("1.1.0.0")]\n' > "$fork/generated/AnchorVersion.cs"
mapfile -t forksrc < <(ls "$root"/integration/beta-anchorchain/source/*.cs | LC_ALL=C sort)
csc "${switches[@]}" -target:library "-out:$fork/AnchorChain.dll" "${refargs[@]}" "${forksrc[@]}" "$fork/generated/GlobalUsings.cs" "$fork/generated/AnchorVersion.cs"
refargs+=("-r:$fork/AnchorChain.dll")
mapfile -t runtimesrc < <(ls "$beta"/runtime/*.cs | LC_ALL=C sort)
csc "${switches[@]}" -target:library "-out:$out/SEST.RuntimeFixes.dll" "${refargs[@]}" "${runtimesrc[@]}"
printf 'namespace Sest.UiFixes { internal static class BuildPins { internal const string RuntimeSha256 = "%s"; } }\n' \
    "$(sha256sum "$out/SEST.RuntimeFixes.dll" | cut -d' ' -f1)" > "$out/generated/Sest.UiFixes.Pins.cs"
mapfile -t uisrc < <(ls "$beta"/ui/*.cs | LC_ALL=C sort)
csc "${switches[@]}" -target:library "-out:$out/SEST.ContactsFix.dll" "${refargs[@]}" "${uisrc[@]}" "$out/generated/Sest.UiFixes.Pins.cs"
t() { csc "${switches[@]}" -target:exe "-out:$out/$1.exe" "${refargs[@]}" "${@:2}"; }
printf 'namespace Sest.IdentifyDataPaths { internal static class BuildPins { internal const string RuntimeSha256 = "%s"; } }\n' \
    "$(sha256sum "$out/SEST.RuntimeFixes.dll" | cut -d' ' -f1)" > "$out/generated/Sest.IdentifyDataPaths.Pins.cs"
t WorldStormsTests "$here/WorldStormsTests.cs"
t WorldClimateTests "$here/WorldClimateTests.cs"
t WorldWeatherMapTests "$here/WorldWeatherMapTests.cs" "$beta/runtime/WeatherPictureRules.cs"
t WorldCommanderBookTests "$here/WorldCommanderBookTests.cs"
t WorldRussianNavyTests "$here/WorldRussianNavyTests.cs"
t WorldCommandersTests "$here/WorldCommandersTests.cs"
t WorldCommanderNameTests "$here/WorldCommanderNameTests.cs"
t WorldBattleBriefingTests "$here/WorldBattleBriefingTests.cs"
t WorldOperationsTests "$here/WorldOperationsTests.cs"
t WorldBattleFlowTests "$here/WorldBattleFlowTests.cs"
t LocalWeatherTests "$here/LocalWeatherTests.cs" "$beta/runtime/LocalWeatherPolicy.cs" "$beta/runtime/StormMapGeometry.cs"
t HookTests "$here/HookTests.cs"
t FormationBoardTests "$here/FormationBoardTests.cs" "$beta/ui/FormationBoardRules.cs" "$beta/ui/FormationModeState.cs" "$beta/ui/WindowFadeRules.cs"
t WindowFadeTests "$here/WindowFadeTests.cs" "$beta/ui/WindowFadeRules.cs"
t UiWithoutContactLogTests "$here/UiWithoutContactLogTests.cs"
t NativeBindingTests "$here/NativeBindingTests.cs"
t CatalogueRuntimeTests "$here/CatalogueRuntimeTests.cs"
t CostRowsTests "$here/CostRowsTests.cs"
t CostBoardTests "$here/CostBoardTests.cs" "$beta/runtime/CostBoardRules.cs" "$beta/runtime/CostNameRules.cs" "$beta/runtime/CombatAmount.cs" "$beta/runtime/CombatPrice.cs" "$beta/runtime/PageBoardRules.cs" "$beta/runtime/CostReportLine.cs" "$beta/runtime/CostLineKind.cs" "$beta/runtime/PageChoice.cs"
t MissionAwardsTests "$here/MissionAwardsTests.cs"
t SaveUnitRenamesTests "$here/SaveUnitRenamesTests.cs" "$beta/runtime/SaveUnitRenameRules.cs"
t WorldRestationTests "$here/WorldRestationTests.cs"
t WorldAirStartTests "$here/WorldAirStartTests.cs"
t WorldBattleCommandTests "$here/WorldBattleCommandTests.cs"
t WorldSideChoiceTests "$here/WorldSideChoiceTests.cs"
t WorldSidesTests "$here/WorldSidesTests.cs"
t WorldSavedGamesTests "$here/WorldSavedGamesTests.cs"
t WorldLandTests "$here/WorldLandTests.cs"
t WorldSitesTests "$here/WorldSitesTests.cs"
t GroundOrderLineTests "$here/GroundOrderLineTests.cs"
t WorldScoreTests "$here/WorldScoreTests.cs"
t WorldNuclearTests "$here/WorldNuclearTests.cs"
t LandMissilesTests "$here/LandMissilesTests.cs" "$here/PageView.cs"
t WorldSpaceTests "$here/WorldSpaceTests.cs" "$here/PageView.cs"
t SpaceViewTests -main:SpaceViewTests "$here/SpaceViewTests.cs" "${runtimesrc[@]}"
t WorldCalmTests "$here/WorldCalmTests.cs" "$here/PageView.cs"
t BuilderNuclearTests "$here/BuilderNuclearTests.cs"
# A stand-in for the Construction Extension, which may not be passed on. It is
# written against DCM's internal types: a copy of DCM with everything public,
# for the compiler only. -unsafe: Mono lets such a module at internal members.
t Publicise "$here/Publicise.cs"
MONO_PATH="$deps:$fork" mono "$out/Publicise.exe" "$dcm" "$out/generated/DynamicCampaignMod.public.dll" "$flat" 2>/dev/null
mkdir -p "$out/builder"
csc "${switches[@]}" -unsafe -target:library "-out:$out/builder/DCMBuildings.dll" "${refargs[@]}" "-r:$out/generated/DynamicCampaignMod.public.dll" "$here/BuilderStandIn.cs"
t WorldLiftTests "$here/WorldLiftTests.cs"
t OwnAirLoadsStaffTests "$here/OwnAirLoadsStaffTests.cs"
t WorldAirliftersTests "$here/WorldAirliftersTests.cs"
t GroundRequestsTests "$here/GroundRequestsTests.cs"
# MNO Ground War, the plugin beside the Runtime, with its data as it ships.
ground="$root/integration/ground-war"
printf 'namespace Mno.Ground { internal static class BuildPins { internal const string RuntimeSha256 = "%s"; } }\n' \
    "$(sha256sum "$out/SEST.RuntimeFixes.dll" | cut -d' ' -f1)" > "$out/generated/Mno.Ground.Pins.cs"
mapfile -t groundcore < <(ls "$ground"/core/*.cs | LC_ALL=C sort)
mapfile -t grounddcm < <(ls "$ground"/dcm/*.cs | LC_ALL=C sort)
csc "${switches[@]}" -target:library "-out:$out/MNO.GroundWar.dll" "${refargs[@]}" "-r:$out/SEST.RuntimeFixes.dll" "${groundcore[@]}" "${grounddcm[@]}" "$out/generated/Mno.Ground.Pins.cs"
rm -rf "$out/ground"; cp -r "$ground/pack" "$out/ground"
t GroundWarTests "$ground/tests/GroundWarTests.cs" "${groundcore[@]}"
t GroundWarDcmTests "$ground/tests/GroundWarDcmTests.cs" "$here/PageView.cs"
t WorldTutorialTests "$here/WorldTutorialTests.cs"
t LandWarTests "$here/LandWarTests.cs" "$here/PageView.cs"
t WorldStartPagesTests "$here/WorldStartPagesTests.cs"
t WorldUnitListsTests "$here/WorldUnitListsTests.cs"
t WorldHullPricesTests "$here/WorldHullPricesTests.cs"
t WorldFixedFleetTests "$here/WorldFixedFleetTests.cs" "$beta/runtime/FleetLedgerRules.cs"
t WorldBaseAccessTests "$here/WorldBaseAccessTests.cs" "$beta/runtime/BaseAccessRules.cs"
# A stand-in DCM fork: another assembly name, DCM's marker type names (as Pacific 2027 is published).
printf 'namespace DynamicCampaignMod.Core.Sim { public class Promotions {} public class Admiralty {} }\nnamespace DynamicCampaignMod.Game.Session { public class CampaignSession {} }\nnamespace DynamicCampaignMod.UI.Start { public class StartScreen {} }\nnamespace DynamicCampaignMod.Core.Data { public class CommanderBook {} public class CampaignDefinition {} }\n' > "$out/generated/DcmForkStandIn.cs"
csc "${switches[@]}" -target:library "-out:$out/DcmForkStandIn.dll" "${refargs[@]}" "$out/generated/DcmForkStandIn.cs"
t DcmForkTests "$here/DcmForkTests.cs"
t DcmFitTests "$here/DcmFitTests.cs"
t AuthorFitTests "$here/AuthorFitTests.cs"
# Stand-in for Pacific 2027's assembly (DynamicCampaignMod.Fork, its own
# namespace): world-commanders reads its portraits in place while it is loaded.
printf 'namespace DynamicCampaignModFork { public static class StandIn {} }\n' > "$out/generated/Pacific2027StandIn.cs"
mkdir -p "$out/p2027"
csc "${switches[@]}" -target:library "-out:$out/p2027/DynamicCampaignMod.Fork.dll" "${refargs[@]}" "$out/generated/Pacific2027StandIn.cs"
t WorldCableTapTests "$here/WorldCableTapTests.cs"
t PilotRestTests "$here/PilotRestTests.cs"
t BaseDamageTests "$here/BaseDamageTests.cs"
t BaseListTests "$here/BaseListTests.cs"
t BaseAlertTests "$here/BaseAlertTests.cs" "$beta/runtime/BaseAlertRules.cs"
t PalletStrikesTests "$here/PalletStrikesTests.cs"
t StealthStrikesTests "$here/StealthStrikesTests.cs"
t MedalTests "$here/MedalTests.cs"
t WorldPressTests "$here/WorldPressTests.cs"
t FlightStoresTests "$here/FlightStoresTests.cs" "$beta/runtime/FlightStoresRules.cs"
t EncyclopediaLoadsTests "$here/EncyclopediaLoadsTests.cs" "$beta/runtime/EncyclopediaLoadsRules.cs" "$beta/runtime/OwnAirLoadsRules.cs"
t LoadoutFlexTests "$here/LoadoutFlexTests.cs" "$beta/runtime/LauncherShareRules.cs" "$beta/runtime/SavedLoadoutsRules.cs" "$beta/runtime/OwnAirLoadsRules.cs"
t WorldMovesOnTests "$here/WorldMovesOnTests.cs"
t BattleSalvosTests "$here/BattleSalvosTests.cs" "$beta/runtime/BattleSalvoRules.cs"
t GcoTogetherTests "$here/GcoTogetherTests.cs"
t CampaignIntelTests "$here/CampaignIntelTests.cs" "$beta/runtime/CampaignIntelPicture.cs"
t MissionEndChoiceTests "$here/MissionEndChoiceTests.cs" "$beta/runtime/MissionEndRules.cs"
t AirfieldPreparationTests "$here/AirfieldPreparationTests.cs" "$beta/runtime/AirfieldPreparationRules.cs"
t DeckStockTests "$here/DeckStockTests.cs" "$beta/runtime/DeckStockRules.cs"
t DeckStockGameTests "$here/DeckStockGameTests.cs"
t UnrepHandoffTests "$here/UnrepHandoffTests.cs" "$beta/runtime/UnrepHandoffRules.cs"
t IniSaveFixTests "$here/IniSaveFixTests.cs" "$beta/runtime/IniSaveRules.cs"
t TerrainLookupTests "$here/TerrainLookupTests.cs"
t BattleProfileTests "$here/BattleProfileTests.cs"
t ModRepeatsTests "$here/ModRepeatsTests.cs"
t IdleWeaponsTests "$here/IdleWeaponsTests.cs"
t ClockCatchUpTests "$here/ClockCatchUpTests.cs"
t WarpTests "$here/WarpTests.cs"
t RangeMemoTests "$here/RangeMemoTests.cs" "$beta/runtime/RangeMemoRules.cs"
t MissileNetworkTests "$here/MissileNetworkTests.cs" "$beta/runtime/MissileNetworkRules.cs"
t StraitsTests "$here/StraitsTests.cs"
t StraitsRoutesTests "$here/StraitsRoutesTests.cs"
t CanalRoutesTests "$here/CanalRoutesTests.cs"
t CanalWaypointsTests "$here/CanalWaypointsTests.cs" "$beta/runtime/CanalWaypointsRules.cs" "$beta/runtime/StraitsData.g.cs"
# A later MQ-25 Stingray plugin, for the shape of its code: other names, other order.
printf 'namespace Later { public static class Hooks { [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] static void AfterBuild(string objectIniName, SeaPower.ObjectBaseParameters obp, bool __result) {} static bool Other(SeaPower.ObjectBaseParameters obp) { return true; } static void Unrelated(string x) {} } }\n' > "$out/generated/StingrayStandIn.cs"
mkdir -p "$out/stingray"
csc "${switches[@]}" -target:library "-out:$out/stingray/MQ25StingrayPlugin.dll" "${refargs[@]}" "$out/generated/StingrayStandIn.cs"
t StingrayWheelsTests "$here/StingrayWheelsTests.cs"
t PopOutSizeTests "$here/PopOutSizeTests.cs" "$beta/runtime/PopOutSizeRules.cs"
t RaiderLightsTests "$here/RaiderLightsTests.cs"
t LoaderCheckTests "$here/LoaderCheckTests.cs" "$beta/runtime/LoaderCheckRules.cs"
t LoadOrderOfferTests "$here/LoadOrderOfferTests.cs" "$beta/runtime/LoadOrderOfferRules.cs"
t LoadoutMergeTests "$here/LoadoutMergeTests.cs" "$beta/runtime/LoadoutMergeRules.cs"
t TopoCampaignMapTests "$here/TopoCampaignMapTests.cs" "$beta/runtime/TopoCampaignRules.cs"
t UnitRulesTests "$here/UnitRulesTests.cs" "$beta/runtime/UnitRulesRules.cs" "$beta/runtime/UnitRulesData.g.cs" "$beta/runtime/LoadoutMergeRules.cs"
t StaleCopyTests "$here/StaleCopyTests.cs" "$beta/runtime/StaleCopyRules.cs" "$beta/runtime/CopiesData.g.cs"
t EditorDefaultsTests "$here/EditorDefaultsTests.cs" "$beta/runtime/EditorDefaultsRules.cs"
t GeneratedForcesTests "$here/GeneratedForcesTests.cs" "$beta/runtime/GeneratedForcesRules.cs" "$beta/runtime/GeneratedForcesData.g.cs"
t EditorPlaceZoomTests "$here/EditorPlaceZoomTests.cs" "$beta/runtime/EditorPlaceZoomRules.cs" "$beta/runtime/EditorDefaultsRules.cs"
t EditorHangarListTests "$here/EditorHangarListTests.cs"
t WorldPlacesTests "$here/WorldPlacesTests.cs" "$beta/runtime/WorldPlacesRules.cs" "$beta/runtime/WorldSeas.g.cs" "$beta/runtime/EditorPlaceZoomRules.cs" \
    "$beta/runtime/EditorDefaultsRules.cs" "$beta/runtime/StormMapGeometry.cs" "$beta/runtime/CanalWaypointsRules.cs" "$beta/runtime/StraitsData.g.cs"
t StrikePlanTests "$here/StrikePlanTests.cs" "$beta/runtime/StrikePlanner.cs" "$beta/runtime/StrikeRules.cs" "$beta/runtime/TacticalRules.cs"
t MnoToolsTests "-r:$managed/System.Xml.Linq.dll" "$here/MnoToolsTests.cs" "$beta/runtime/TacticalRules.cs" "$beta/runtime/ContactListRules.cs" "$beta/runtime/StrikeRules.cs" "$beta/runtime/MapToolsRules.cs" "$beta/runtime/MnoToolsRules.cs" "$beta/runtime/AircraftGroupingRules.cs" "$beta/runtime/StormMapGeometry.cs" "$beta/runtime/SalvoSelectRules.cs"
t ResupplyMenuTests "$here/ResupplyMenuTests.cs" "$beta/runtime/ResupplyRules.cs"
t MenuWheelTests "$here/MenuWheelTests.cs" "$beta/runtime/MenuWheelRules.cs"
t GcoMenuTests "$here/GcoMenuTests.cs"
t LoadoutsPageTests "$here/LoadoutsPageTests.cs" "$beta/runtime/LoadoutsPageRules.cs" "$beta/runtime/OwnAirLoadsRules.cs"
t GalleryLinkTests "-r:$managed/System.Xml.Linq.dll" "$here/GalleryLinkTests.cs" "$beta/runtime/GalleryLinkRules.cs" "$beta/runtime/MnoToolsRules.cs"
t GallerySheetTests "$here/GallerySheetTests.cs" "$beta/runtime/GallerySheetRules.cs" "$beta/runtime/OwnAirLoadsRules.cs" "$beta/runtime/SavedLoadoutsRules.cs"
t CitationFrontTests "$here/CitationFrontTests.cs"
t TaskForcePortraitTests "$here/TaskForcePortraitTests.cs" "$beta/runtime/TaskForcePortraitRules.cs"
t NationLoadingTests "$here/NationLoadingTests.cs" "$beta/runtime/NationLoadingRules.cs"
t MapCursorNotesTests "$here/MapCursorNotesTests.cs" "$beta/runtime/MapCursorRules.cs"
t MetocTests "$here/MetocTests.cs" "$beta/runtime/Metoc.cs" "$beta/runtime/MetocLive.cs" "$beta/runtime/StormSidecar.cs" "$beta/runtime/LocalWeatherPolicy.cs" "$beta/runtime/StormMapGeometry.cs"
t MissionWeatherTests "$here/MissionWeatherTests.cs" "$beta/runtime/MissionWeatherRules.cs" "$beta/runtime/PlacedWeatherRules.cs" "$beta/runtime/MissionStormRules.cs" "$beta/runtime/MissionWeatherMapRules.cs" "$beta/runtime/ZoneSensorRules.cs" "$beta/runtime/Metoc.cs" "$beta/runtime/LocalWeatherPolicy.cs" "$beta/runtime/StormMapGeometry.cs" \
    "$beta/runtime/WeatherGridRules.cs" "$beta/runtime/StormSidecar.cs"
t PlacedWeatherTests "$here/PlacedWeatherTests.cs" "$beta/runtime/PlacedWeatherRules.cs" "$beta/runtime/MissionStormRules.cs" "$beta/runtime/MissionWeatherRules.cs" "$beta/runtime/MissionWeatherMapRules.cs" "$beta/runtime/ZoneSensorRules.cs" "$beta/runtime/Metoc.cs" "$beta/runtime/LocalWeatherPolicy.cs" "$beta/runtime/StormMapGeometry.cs" \
    "$beta/runtime/WeatherGridRules.cs" "$beta/runtime/StormSidecar.cs"
t ZoneSensorTests "$here/ZoneSensorTests.cs"
t WeatherGridTests "$here/WeatherGridTests.cs" "$beta/runtime/WeatherGridRules.cs" "$beta/runtime/MissionWeatherRules.cs" "$beta/runtime/PlacedWeatherRules.cs" "$beta/runtime/MissionStormRules.cs" "$beta/runtime/MissionWeatherMapRules.cs" "$beta/runtime/ZoneSensorRules.cs" "$beta/runtime/Metoc.cs" "$beta/runtime/LocalWeatherPolicy.cs" "$beta/runtime/StormMapGeometry.cs" "$beta/runtime/StormSidecar.cs"
t BattleZonesTests "$here/BattleZonesTests.cs"
t SensorWeatherTests "$here/SensorWeatherTests.cs" "$beta/runtime/MissionWeatherRules.cs" "$beta/runtime/PlacedWeatherRules.cs" "$beta/runtime/MissionStormRules.cs" "$beta/runtime/MissionWeatherMapRules.cs" "$beta/runtime/ZoneSensorRules.cs" "$beta/runtime/Metoc.cs" "$beta/runtime/LocalWeatherPolicy.cs" "$beta/runtime/StormMapGeometry.cs" \
    "$beta/runtime/WeatherGridRules.cs" "$beta/runtime/StormSidecar.cs"
t EditorMapTests "$here/EditorMapTests.cs" "$beta/runtime/EditorMapRules.cs" "$beta/runtime/EditorLandMask.g.cs" "$beta/runtime/SeaIceMapRules.cs" "$beta/runtime/SeaIceModel.cs" "$beta/runtime/SeaIceRules.cs" "$beta/runtime/SeaIceWake.cs" \
    "$beta/runtime/SeaIceData.g.cs" "$beta/runtime/SeaIceArcticData.g.cs" "$beta/runtime/SeaIceAntarcticData.g.cs" "$beta/runtime/CampaignIceRules.cs" "$beta/runtime/PlacedWeatherRules.cs" "$beta/runtime/MissionStormRules.cs" "$beta/runtime/MissionWeatherRules.cs" \
    "$beta/runtime/MissionWeatherMapRules.cs" "$beta/runtime/ZoneSensorRules.cs" "$beta/runtime/Metoc.cs" "$beta/runtime/LocalWeatherPolicy.cs" "$beta/runtime/StormMapGeometry.cs" "$beta/runtime/WeatherGridRules.cs" "$beta/runtime/StormSidecar.cs"
t MissionStormTests "$here/MissionStormTests.cs" "$beta/runtime/MissionStormRules.cs" "$beta/runtime/MissionWeatherRules.cs" "$beta/runtime/PlacedWeatherRules.cs" "$beta/runtime/MissionWeatherMapRules.cs" "$beta/runtime/ZoneSensorRules.cs" "$beta/runtime/Metoc.cs" \
    "$beta/runtime/LocalWeatherPolicy.cs" "$beta/runtime/StormMapGeometry.cs" "$beta/runtime/WeatherGridRules.cs" "$beta/runtime/StormSidecar.cs" "$beta/runtime/EditorMapRules.cs" "$beta/runtime/EditorLandMask.g.cs" "$beta/runtime/SeaIceMapRules.cs" \
    "$beta/runtime/SeaIceModel.cs" "$beta/runtime/SeaIceRules.cs" "$beta/runtime/SeaIceWake.cs" "$beta/runtime/SeaIceData.g.cs" "$beta/runtime/SeaIceArcticData.g.cs" "$beta/runtime/SeaIceAntarcticData.g.cs" "$beta/runtime/CampaignIceRules.cs"
mapfile -t identifysrc < <(ls "$beta"/identify/*.cs | LC_ALL=C sort)
t PathTests "$here/PathTests.cs" "${identifysrc[@]}" "$out/generated/Sest.IdentifyDataPaths.Pins.cs"
t CampaignIceTests "$here/CampaignIceTests.cs" "$beta/runtime/CampaignIceRules.cs" "$beta/runtime/SeaIceModel.cs" "$beta/runtime/SeaIceRules.cs" \
    "$beta/runtime/SeaIceWake.cs" "$beta/runtime/SeaIceData.g.cs" "$beta/runtime/SeaIceArcticData.g.cs" "$beta/runtime/SeaIceAntarcticData.g.cs"
set +e

# A workshop folder whose DCM is the image under review (the other DLLs as captured).
ws="$work/workshop"; rm -rf "$ws"; mkdir -p "$ws"
for d in "$workshop"/*/; do ln -s "$d" "$ws/$(basename "$d")"; done
rm "$ws/3813157776"; mkdir -p "$ws/3813157776"
for f in "$workshop"/3813157776/*; do ln -s "$f" "$ws/3813157776/"; done
ln -sf "$dcm" "$ws/3813157776/DynamicCampaignMod.dll"

export MONO_PATH="$deps:$fork"
hormuz="$root/integration/test-campaigns/Test_Campaigns/dynamic_campaigns/sest-test-hormuz-weather"
gco="$root/integration/world-sandbox/SEST_World_Campaign"
# The two regional cuts of GCO no longer ship; the runtime still knows their ids (fixtures/retired-gco-campaigns).
retired="$root/integration/beta-feature-parity/tests/fixtures/retired-gco-campaigns"
failed=0; passed=0
run() {
    local name=$1; shift
    # Mono warns that Unity's class libraries are not its own; that text is not a result.
    if (cd "$root" && "$@") > "$work/$name.log" 2>&1; then passed=$((passed + 1))
        echo "PASS $name: $(grep -v -e 'mono runtime and class libraries' -e 'out of sync library' -e 'update one from git' -e 'the other too' -e 'Do not report this' -e 'broken mono install' -e 'If you see other errors' -e 'fix your mono install' -e '^[[:space:]]*$' "$work/$name.log" | tail -1)"
    else failed=$((failed + 1)); echo "FAIL $name (log $work/$name.log):"; tail -15 "$work/$name.log" | sed 's/^/    /'; fi
}
echo "DCM image under review: $(sha256sum "$dcm" | cut -d' ' -f1) ($dcm)"
run world-placed-storms mono "$out/WorldStormsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" "$hormuz/sest-weather.json"
run world-climate mono "$out/WorldClimateTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$root/tools/tests/sest_climate_cases.json" \
    "$retired/sest-gco-northern-flank-2028/campaign.json" "$retired/sest-gco-northern-sea-route-2028/campaign.json"
run world-weather-map mono "$out/WorldWeatherMapTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-commander-book mono "$out/WorldCommanderBookTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$root/mods-source/3813157776" "$root/integration/dist/SEST_Integration/dynamic_campaigns/sest-world-regions-2028/campaign.json" \
    "$root/integration/test-campaigns/Test_Campaigns/dynamic_campaigns"
run world-russian-navy mono "$out/WorldRussianNavyTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$root/mods-source/3813157776" "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" \
    "$retired/sest-gco-northern-flank-2028/campaign.json" \
    "$retired/sest-gco-northern-sea-route-2028/campaign.json"
run world-commanders mono "$out/WorldCommandersTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$root/mods-source/3813157776" "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$gco/gco_commanders/manifest.json" "$hormuz/campaign.json" \
    "$out/p2027/DynamicCampaignMod.Fork.dll"
run world-commander-name mono "$out/WorldCommanderNameTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll"
run world-battle-briefing mono "$out/WorldBattleBriefingTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$gco" "$hormuz/campaign.json"
run local-battle-weather mono "$out/LocalWeatherTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$hormuz" "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run campaign-map-sea-ice mono "$out/CampaignIceTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$root/integration/test-campaigns/Test_Campaigns/dynamic_campaigns"
run world-service-and-strike-bindings mono "$out/WorldOperationsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws"
run world-battle-preparation-and-exit mono "$out/WorldBattleFlowTests.exe" "$flat" "$out/SEST.ContactsFix.dll" "$ws/3813157776/DynamicCampaignMod.dll"
run runtime-mission-awards mono "$out/MissionAwardsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws"
run world-restation-and-start-chart mono "$out/WorldRestationTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-air-starts mono "$out/WorldAirStartTests.exe" "$flat" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-battle-command mono "$out/WorldBattleCommandTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-side-choice mono "$out/WorldSideChoiceTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-player-sides mono "$out/WorldSidesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-saved-games mono "$out/WorldSavedGamesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-land-war mono "$out/WorldLandTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-sites mono "$out/WorldSitesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run ground-forces-windows mono "$out/GroundOrderLineTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll"
run world-score mono "$out/WorldScoreTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-nuclear mono "$out/WorldNuclearTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run land-missiles mono "$out/LandMissilesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-space mono "$out/WorldSpaceTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" ${MNO_CONSTRUCTION:+"$MNO_CONSTRUCTION"}
run space-view mono "$out/SpaceViewTests.exe" "$flat" "$ws/3813157776/DynamicCampaignMod.dll"
run world-calm mono "$out/WorldCalmTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run builder-nuclear mono "$out/BuilderNuclearTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$dcm" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$out/builder"
run builder-nuclear-loaded-later mono "$out/BuilderNuclearTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$dcm" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$out/builder" late
# MNO_CONSTRUCTION: the installed folder of the Construction Extension itself (Workshop 3849094699).
if [ -n "${MNO_CONSTRUCTION:-}" ]; then run builder-nuclear-real mono "$out/BuilderNuclearTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$dcm" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$MNO_CONSTRUCTION"; fi
run own-loadouts-for-commanders mono "$out/OwnAirLoadsStaffTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll"
run world-lift mono "$out/WorldLiftTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run ground-requests mono "$out/GroundRequestsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-airlifters mono "$out/WorldAirliftersTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-tutorial mono "$out/WorldTutorialTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run ground-war-rules mono "$out/GroundWarTests.exe" "$ground" "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
for side in blue red; do
    run "ground-war-$side" mono "$out/GroundWarDcmTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
        "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$out/MNO.GroundWar.dll" "$side"
    run "ground-war-divisions-$side" mono "$out/GroundWarDcmTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
        "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$out/MNO.GroundWar.dll" "$side" divisions
done
run ground-war-captain mono "$out/GroundWarDcmTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$out/MNO.GroundWar.dll" blue captain
for side in blue red; do
    run "land-war-$side" mono "$out/LandWarTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
        "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$side"
done
run world-start-pages mono "$out/WorldStartPagesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$root/mods-source/3813157776"
run world-unit-lists mono "$out/WorldUnitListsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-hull-prices mono "$out/WorldHullPricesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-fixed-fleet mono "$out/WorldFixedFleetTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run world-base-access mono "$out/WorldBaseAccessTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run dcm-beside-a-fork mono "$out/DcmForkTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" "$out/DcmForkStandIn.dll"
run dcm-new-version-fit mono "$out/DcmFitTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" "$work/dcm-fit"
run other-mods-new-version-fit mono "$out/AuthorFitTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws" "$work/author-fit"
run world-cable-tap-and-distractions mono "$out/WorldCableTapTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run pilot-rest-crewed-only mono "$out/PilotRestTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$root/mods-source"
run base-damage-in-reports mono "$out/BaseDamageTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run bases-list mono "$out/BaseListTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$gco/dynamic_campaigns/sest-world-regions-2028/sest-tutorial.json"
run pallet-strikes mono "$out/PalletStrikesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$root/mods-source" "$root/integration/dist/SEST_Integration"
run stealth-strikes mono "$out/StealthStrikesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run medals mono "$out/MedalTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run gco-newspapers mono "$out/WorldPressTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$root/mods-source/3813157776"
run flight-stores mono "$out/FlightStoresTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$root/mods-source" "$flat/Seapower-Scripts.dll" ${MNO_OTHER_GAME:+"$MNO_OTHER_GAME"}
run encyclopedia-loads mono "$out/EncyclopediaLoadsTests.exe" "$root"/integration/dist/SEST_Integration/aircraft/{usn,raaf}_fa-18f.ini "$flat" "$out/SEST.RuntimeFixes.dll" "$root/integration/runtime-fixes/sest_runtime.ini" ${MNO_OTHER_GAME:+"$MNO_OTHER_GAME"}
run loadout-flex mono "$out/LoadoutFlexTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" "$root/mods-source"
run world-moves-on mono "$out/WorldMovesOnTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run battle-salvos mono "$out/BattleSalvosTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" "$flat/Seapower-Scripts.dll" ${MNO_OTHER_GAME:+"$MNO_OTHER_GAME"}
# MNO_GCO_SAVE: a saved game of GCO (Career or not) to load with everything on.
run gco-together mono "$out/GcoTogetherTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json" ${MNO_GCO_SAVE:+"$MNO_GCO_SAVE"}
run base-alerts env -u MONO_PATH mono "$out/BaseAlertTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root/integration/campaign/SEST_Campaign/campaigns" ${MNO_OTHER_GAME:+"$MNO_OTHER_GAME"}
run campaign-intel-situation mono "$out/CampaignIntelTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run mission-end-choice mono "$out/MissionEndChoiceTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run airfield-preparation env -u MONO_PATH mono "$out/AirfieldPreparationTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root/integration/campaign/SEST_Campaign/campaigns"
run deck-stock-costs mono "$out/DeckStockTests.exe"
run deck-stock-game-types mono "$out/DeckStockGameTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run unrep-handoff mono "$out/UnrepHandoffTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run ini-save-fix mono "$out/IniSaveFixTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run terrain-lookup mono "$out/TerrainLookupTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$work/terrain-lookup"
run battle-profile mono "$out/BattleProfileTests.exe" "$flat" "$out/SEST.ContactsFix.dll"
run mod-repeats mono "$out/ModRepeatsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" $(ls "$ws"/3774859959/J15Systems.dll "$ws"/3774859959/CV16.dll "$ws"/3840865933/CV17.dll "$ws"/3769142422/J16Systems.dll "$ws"/3774572038/Z20RotorVisualSync.dll "$ws"/3559495372/AirborneSideGuns.dll 2>/dev/null)
run idle-weapons mono "$out/IdleWeaponsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run clock-catch-up mono "$out/ClockCatchUpTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run warp mono "$out/WarpTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run range-memo mono "$out/RangeMemoTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run missile-network mono "$out/MissileNetworkTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3784474738/SATCOM.dll" "$ws/3784474738/ExtendedGuidance.dll"
run turkish-straits mono "$out/StraitsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run turkish-straits-routes mono "$out/StraitsRoutesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll"
run canal-routes mono "$out/CanalRoutesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll"
run canal-waypoints mono "$out/CanalWaypointsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run pop-out-size-limit mono "$out/PopOutSizeTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3826396311/SeaPowerPopOut.dll"
run stingray-wheels-later-version mono "$out/StingrayWheelsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$out/stingray/MQ25StingrayPlugin.dll" first
# Captures before 26 December 2026 do not hold the Stingray's plugin.
stingray="$ws/3851166726/MQ25StingrayPlugin.dll"
if [ -f "$stingray" ]; then run stingray-wheels mono "$out/StingrayWheelsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$stingray"
else echo "SKIP stingray-wheels: no 3851166726/MQ25StingrayPlugin.dll in the references"; fi
run b21-lights mono "$out/RaiderLightsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run mno-loader-check mono "$out/LoaderCheckTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$work/loader-check"
run load-order-entry mono "$out/LoadOrderOfferTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root/integration/edition/overrides/LOAD-ORDER.txt"
run loadout-merge mono "$out/LoadoutMergeTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run topo-planning-maps mono "$out/TopoCampaignMapTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3826122523" "$dcm"
run map-cursor-boxes mono "$out/MapCursorNotesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3826122523" "$dcm"
# MNO_OTHER_GAME: another build's Seapower-Scripts.dll, to check the same members there.
run strike-plan mono "$out/StrikePlanTests.exe"
run mno-own-tools mono "$out/MnoToolsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root/integration/runtime-fixes/sest_runtime.ini" ${MNO_OTHER_GAME:+"$MNO_OTHER_GAME"}
# Every [CT] UNREP in the capture; MNO_UNREP adds others (paths with spaces between them).
unreps=(); for f in "$ws/3817593145/UNREP.dll" "$ws/3864104394/UNREP.dll" ${MNO_UNREP:-}; do [ -f "$f" ] && unreps+=("$f"); done
run resupply-menu mono "$out/ResupplyMenuTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root/integration/runtime-fixes/sest_runtime.ini" "${MNO_OTHER_GAME:--}" "${unreps[@]}"
run menu-wheel mono "$out/MenuWheelTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root/integration/runtime-fixes/sest_runtime.ini"
run gallery-link mono "$out/GalleryLinkTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root/integration/runtime-fixes/sest_runtime.ini" \
    "$root/integration/dist/SEST_Integration/Gallery/gallery.html" "$dcm" ${MNO_OTHER_GAME:+"$MNO_OTHER_GAME"}
run gco-menu mono "$out/GcoMenuTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root/integration/runtime-fixes/sest_runtime.ini" "$dcm" \
    "$root/integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns" ${MNO_OTHER_GAME:+"$MNO_OTHER_GAME"}
run loadouts-page mono "$out/LoadoutsPageTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root/integration/runtime-fixes/sest_runtime.ini" "$root/mods-source" ${MNO_OTHER_GAME:+"$MNO_OTHER_GAME"}
run gallery-sheet mono "$out/GallerySheetTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root/mods-source"
run citation-front mono "$out/CitationFrontTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$dcm"
run task-force-portraits mono "$out/TaskForcePortraitTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root/integration/runtime-fixes/sest_runtime.ini" \
    "$root/integration/dist/SEST_Integration/gco_commanders" "$root/integration/dist/SEST_Integration/campaigns" ${MNO_OTHER_GAME:+"$MNO_OTHER_GAME"}
run loading-screens-by-nation mono "$out/NationLoadingTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root/integration/runtime-fixes/sest_runtime.ini" \
    "$root/integration/gallery/SEST_Gallery/Gallery" "$root/integration/dist/SEST_Integration/missions" "$root/integration/gallery/loading_nations.tsv" ${MNO_OTHER_GAME:+"$MNO_OTHER_GAME"}
run unit-rules mono "$out/UnitRulesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run copied-unit-files mono "$out/StaleCopyTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root" "$work/stale-copies"
run editor-date-and-world-places mono "$out/EditorDefaultsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" \
    "$root/mods-source/_vanilla/original/campaigns" "$root/integration/editor-places/editor-places"
# The census of every captured unit, for the lists in the built missions to
# be worked out again by the Runtime's own code and compared.
python3 -I "$root/integration/generated-forces/forces.py" census --dump "$out/generated-forces-census.tsv" >/dev/null
run generated-forces mono "$out/GeneratedForcesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$out/generated-forces-census.tsv" \
    "$root/integration/generated-forces/build-report.json" "$root/integration/generated-forces/missions"
run editor-places-by-zoom mono "$out/EditorPlaceZoomTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" \
    "$root/mods-source/_vanilla/original/campaigns" "$root/integration/editor-places/editor-places"
run editor-hangar-list mono "$out/EditorHangarListTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run world-places mono "$out/WorldPlacesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" \
    "$root/mods-source/_vanilla/original/campaigns" "$root/integration/editor-places/editor-places"
run metoc-and-tacview mono "$out/MetocTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$root/tools/tests/live_weather_sample.json"
run mission-weather mono "$out/MissionWeatherTests.exe"
run placed-weather mono "$out/PlacedWeatherTests.exe"
run mission-storms mono "$out/MissionStormTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" "$gco/dynamic_campaigns/sest-world-regions-2028/sest-climate.json"
run editor-sea-ice-and-weather mono "$out/EditorMapTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" "$gco/dynamic_campaigns/sest-world-regions-2028/sest-climate.json"
run zoned-weather-binding mono "$out/ZoneSensorTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run weather-data-sets mono "$out/WeatherGridTests.exe" "$root/tools/tests/weather_grid_sample.json"
run battle-zone-sensors mono "$out/BattleZonesTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" "$hormuz" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run sensor-weather mono "$out/SensorWeatherTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
# Other authors' mods as captured: Pop-Out Windows, Group Manager, Contact Log,
# Combat Cost Tracker, Identify Expanded.
echo "Pop-Out Windows under review: $(sha256sum "$workshop/3826396311/SeaPowerPopOut.dll" | cut -d' ' -f1)"
run native-bindings mono "$out/NativeBindingTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$ws"
run native-plugin-transpilers mono "$out/HookTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$out/SEST.ContactsFix.dll" "$ws"
run mno-formation-layout mono "$out/FormationBoardTests.exe" "$flat" "$out/SEST.ContactsFix.dll"
run windows-see-through mono "$out/WindowFadeTests.exe" "$flat" "$out/SEST.ContactsFix.dll"
run ui-without-contact-log mono "$out/UiWithoutContactLogTests.exe" "$flat" "$out/SEST.ContactsFix.dll" "$ws"
run price-factory-caching mono "$out/CatalogueRuntimeTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll" "$out/SEST.ContactsFix.dll"
run cost-rows-and-sest-catalog-fallback mono "$out/CostRowsTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run cost-board mono "$out/CostBoardTests.exe" "$flat" "$out/SEST.RuntimeFixes.dll"
run save-unit-renames mono "$out/SaveUnitRenamesTests.exe" --dcm "$flat" "$out/SEST.RuntimeFixes.dll" "$ws/3813157776/DynamicCampaignMod.dll" \
    "$gco/dynamic_campaigns/sest-world-regions-2028/campaign.json"
run identify-path-detours mono "$out/PathTests.exe" "$ws/3790594162/IdentifyExpanded.dll"
echo "$passed passed, $failed failed"
[ $failed -eq 0 ]
