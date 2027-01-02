#!/usr/bin/env bash
# Builds and runs the MNO Loader preparer tests, the Keel flavour tests of
# the SEST beta mods, and the R16 fork's own assembly-preload-policy,
# beta-api-regressions and loader-source-contracts groups, which show the
# fork is unchanged.
#
#   integration/mno-loader/tests/run-tests.sh <MNO build folder> <scratch folder> [references folder] [Keel source folder]
#
# The MNO build folder is the output of build.sh. The Keel source folder is a
# checkout of R.A.T.S. Keel (or KEEL_SOURCE); its lib/AnchorChain.keel.bin
# (Anchor Chain 1.1.0) is read as data, for the 1.1.0 resolve checks, and is
# never copied anywhere else. Everything this script makes goes into the
# scratch folder; nothing in the repository changes.
set -uo pipefail
if [ $# -lt 2 ]; then echo "usage: $0 <MNO build folder> <scratch folder> [references folder]" >&2; exit 2; fi
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
root=$(cd "$here/../../.." && pwd)
build=$(cd "$1" && pwd)
mkdir -p "$2"; work=$(cd "$2" && pwd)
refs=$(cd "${3:-${SEST_REFERENCES:?give the references folder as the third argument or in SEST_REFERENCES}}" && pwd)
keelsrc=${4:-${KEEL_SOURCE:-}}
ac110=""
[ -n "$keelsrc" ] && [ -f "$keelsrc/lib/AnchorChain.keel.bin" ] && ac110="$keelsrc/lib/AnchorChain.keel.bin"
managed="$refs/managed"; core="$refs/bepinex/core"; plugins="$refs/bepinex/plugins"; workshop="$refs/workshop/library-1"
sdk=$(dotnet --list-sdks | awk '$1 ~ /^([89]|[1-9][0-9])\./ { v = $1; p = $2 } END { gsub(/[\[\]]/, "", p); if (v != "") print p "/" v }')
csc() { dotnet "$sdk/Roslyn/bincore/csc.dll" "$@"; }
set -e

# FLAT: every managed and BepInEx DLL in one folder (the tests' native path).
# DEPS: the same without the base class library, for MONO_PATH.
flat="$work/flat"; deps="$work/deps"; fork="$work/fork"
mkdir -p "$flat" "$deps" "$fork/generated"
for f in "$managed"/*.dll "$core"/*.dll "$plugins/AnchorChain.Preloader.dll"; do
    ln -sf "$f" "$flat/"
    case "$(basename "$f")" in mscorlib.dll|netstandard.dll|System.dll|System.*.dll|Mono.Security.dll|Microsoft.Win32.Registry.dll) ;; *) ln -sf "$f" "$deps/";; esac
done

refargs=()
for n in mscorlib netstandard System System.Core System.Xml System.Numerics Seapower-Scripts Noesis.NoesisGUI UniRx UnityEngine \
    UnityEngine.CoreModule UnityEngine.IMGUIModule UnityEngine.InputLegacyModule UnityEngine.ParticleSystemModule Unity.Entities Unity.Collections Unity.Mathematics; do refargs+=("-r:$managed/$n.dll"); done
refargs+=("-r:$core/0Harmony.dll" "-r:$core/BepInEx.dll" "-r:$core/Mono.Cecil.dll" "-r:$plugins/AnchorChain.Preloader.dll")
switches=(-nostdlib -noconfig -deterministic -optimize+ -langversion:12 -platform:anycpu -nologo -warn:0)

# The R16 fork, built from its unchanged sources as build-roslyn.ps1 builds it.
printf 'global using System;\nglobal using System.IO;\nglobal using System.Linq;\nglobal using System.Collections.Generic;\n' > "$fork/generated/GlobalUsings.cs"
printf '[assembly:System.Reflection.AssemblyVersion("1.1.0.0")]\n[assembly:System.Reflection.AssemblyFileVersion("1.1.0.0")]\n' > "$fork/generated/AnchorVersion.cs"
mapfile -t forksrc < <(ls "$root"/integration/beta-anchorchain/source/*.cs | LC_ALL=C sort)
csc "${switches[@]}" -target:library "-out:$fork/AnchorChain.dll" "${refargs[@]}" "${forksrc[@]}" "$fork/generated/GlobalUsings.cs" "$fork/generated/AnchorVersion.cs"
csc "${switches[@]}" -target:library "-out:$fork/SEST.BetaSafeBootstrap.dll" "${refargs[@]}" "$root/integration/beta-anchorchain/SEST.BetaSafeBootstrap.cs"
tests="$root/integration/beta-feature-parity/tests"
csc "${switches[@]}" -target:exe "-out:$fork/AssemblyPolicyTests.exe" "${refargs[@]}" "-r:$fork/AnchorChain.dll" "$tests/AssemblyPolicyTests.cs"
mapfile -t betaapi < <(ls "$tests"/BetaApiTests*.cs | LC_ALL=C sort)
csc "${switches[@]}" -target:exe "-out:$fork/BetaApiTests.exe" "${refargs[@]}" "-r:$fork/AnchorChain.dll" "${betaapi[@]}"
# The three SEST beta mods and the ground war, fork flavour, from their unchanged sources with
# this compiler, as build-roslyn.ps1 builds them (the Keel flavour tests
# compare the Keel flavour's IL with these, method by method).
beta="$root/integration/beta-feature-parity"
forkmods="$work/fork-mods"
mkdir -p "$forkmods/generated"
mapfile -t runtimesrc < <(ls "$beta"/runtime/*.cs | LC_ALL=C sort)
csc "${switches[@]}" -target:library "-out:$forkmods/SEST.RuntimeFixes.dll" "${refargs[@]}" "-r:$fork/AnchorChain.dll" "${runtimesrc[@]}"
runtimesha=$(sha256sum "$forkmods/SEST.RuntimeFixes.dll" | cut -d' ' -f1)
for ns in Sest.UiFixes Sest.IdentifyDataPaths Mno.Ground; do
    printf 'namespace %s { internal static class BuildPins { internal const string RuntimeSha256 = "%s"; } }\n' "$ns" "$runtimesha" > "$forkmods/generated/$ns.Pins.cs"
done
mapfile -t uisrc < <(ls "$beta"/ui/*.cs | LC_ALL=C sort)
csc "${switches[@]}" -target:library "-out:$forkmods/SEST.ContactsFix.dll" "${refargs[@]}" "-r:$fork/AnchorChain.dll" "${uisrc[@]}" "$forkmods/generated/Sest.UiFixes.Pins.cs"
csc "${switches[@]}" -target:library "-out:$forkmods/SEST.IdentifyDataPaths.dll" "${refargs[@]}" "-r:$fork/AnchorChain.dll" "$beta"/identify/*.cs "$forkmods/generated/Sest.IdentifyDataPaths.Pins.cs"
mapfile -t groundsrc < <(ls "$root"/integration/ground-war/core/*.cs "$root"/integration/ground-war/dcm/*.cs | LC_ALL=C sort)
csc "${switches[@]}" -target:library "-out:$forkmods/MNO.GroundWar.dll" "${refargs[@]}" "-r:$fork/AnchorChain.dll" "-r:$forkmods/SEST.RuntimeFixes.dll" "${groundsrc[@]}" "$forkmods/generated/Mno.Ground.Pins.cs"
# The Keel flavour, twice, to show the build is reproducible.
"$root/integration/mno-loader/build-keel-mods.sh" "$work/keel-mods" "$build" "$refs" > "$work/keel-mods.log" 2>&1
"$root/integration/mno-loader/build-keel-mods.sh" "$work/keel-mods-again" "$build" "$refs" > "$work/keel-mods-again.log" 2>&1
# The MNO tests reference only the base class library and Cecil.
csc "${switches[@]}" -target:exe "-out:$work/PreparerTests.exe" "${refargs[@]}" "$here/PreparerTests.cs"
csc "${switches[@]}" -target:exe "-out:$work/KeelModTests.exe" "${refargs[@]}" "$here/KeelModTests.cs"
csc "${switches[@]}" -target:exe "-out:$work/KeelReviewTests.exe" "${refargs[@]}" "$here/KeelReviewTests.cs"
csc "${switches[@]}" -target:exe "-out:$work/ConstructionTests.exe" "${refargs[@]}" "$here/ConstructionTests.cs"
csc "${switches[@]}" -target:exe "-out:$work/ClmTranspilerProbe.exe" "${refargs[@]}" "$here/ClmTranspilerProbe.cs"
csc "${switches[@]}" -target:exe "-out:$work/GhostSharkTranspilerProbe.exe" "${refargs[@]}" "$here/GhostSharkTranspilerProbe.cs"
csc "${switches[@]}" -target:exe "-out:$work/JmsdfLookupProbe.exe" "${refargs[@]}" "$here/JmsdfLookupProbe.cs"
csc "${switches[@]}" -target:exe "-out:$work/HookProbe.exe" "${refargs[@]}" "$here/HookProbe.cs"
csc "${switches[@]}" -target:exe "-out:$work/WorkerRoomTests.exe" "${refargs[@]}" "$here/WorkerRoomTests.cs"
# The probe DLLs: shapes of Anchor Chain and BepInEx entries that no captured
# image has, each in its own mod folder. They compile against the captured
# Workshop Anchor Chain 1.3.0 and are never installed anywhere.
probes="$work/probes"
rm -rf "$probes"
for f in "$here"/probes/*.cs; do
    n=$(basename "$f" .cs)
    mkdir -p "$probes/$n"
    csc "${switches[@]}" -target:library "-out:$probes/$n/$n.dll" "${refargs[@]}" "-r:$workshop/3380210757/AnchorChain.dll" "$f"
done
set +e

status=0
t() {
    local name=$1; shift
    local log="$work/$name.log"
    "$@" > "$log" 2>&1; local code=$?
    if [ $code -eq 0 ]; then echo "PASS $name"; else echo "FAIL $name ($code), see $log"; status=1; fi
    grep -E "^FAIL|^NOT RUN|^Keel flavour|checks passed|checks: |MNO Loader preparer checks|^pass [0-9]|Ran [0-9]+ tests|^OK|^FAILED" "$log" | head -${LINES_PER:-40} | sed 's/^/    /'
}
reproducible() {
    local n
    for n in SEST.RuntimeFixes.dll SEST.ContactsFix.dll SEST.IdentifyDataPaths.dll MNO.GroundWar.dll build-receipt.json; do
        cmp "$work/keel-mods/$n" "$work/keel-mods-again/$n" || return 1
    done
    echo "Keel flavour checks passed: two builds are byte-identical"
}
t keel-mods-reproducible reproducible
export MONO_PATH="$deps:$fork"
t mno-loader-preparer mono "$work/PreparerTests.exe" "$build" "$fork/AnchorChain.dll" "$refs" "$work/scratch" "$probes" "$work/keel-mods"
# The Keel flavour tests read images with Cecil only; the fork's AnchorChain
# stays off MONO_PATH so nothing can bind it by name. They also check again
# the images the preparer pass above adapted.
MONO_PATH="$deps" t keel-mods mono "$work/KeelModTests.exe" "$work/keel-mods" "$build" "$fork/AnchorChain.dll" "$refs" "$forkmods" \
    "$root/integration/beta-feature-parity/candidates/R16-20261125" "$work/keel-scratch" \
    "$work/scratch/BepInEx/cache/Keel-prepared/io.github.sest-hobby.mno-loader" ${ac110:+"$ac110"}
# The Construction Extension's image comes from a PC capture; without it only
# the bridges are tested.
MONO_PATH="$deps" t construction-extension mono "$work/ConstructionTests.exe" "$build" "$refs" "$work/construction"
for mode in plain during before calm; do
    MONO_PATH="$deps:$build" t "worker-room-$mode" mono "$work/WorkerRoomTests.exe" "$build" "$refs" "$work/worker-room" "$mode"
done
# MNO's Keel-only review needs the authors' own images, which only a PC
# capture holds (references/workshop/keel-review/<Workshop id>/<file>).
if [ -d "$refs/workshop/keel-review" ]; then
    MONO_PATH="$deps" t keel-review mono "$work/KeelReviewTests.exe" "$build" "$refs" "$work/review-scratch"
    # Custom Loadout Editor's own transpiler on HarmonyX's reading of the
    # game method: the published image makes the patch the PC rejected, the
    # image the review above wrote makes the intended one.
    clm="$refs/workshop/keel-review/3606134711/LoadoutManagerBeta.dll"
    fixed=$(ls "$work"/review-scratch/BepInEx/cache/Keel-compat/io.github.sest-hobby.mno-loader/694e86cf*/LoadoutManagerBeta.dll 2>/dev/null | head -1)
    if [ -f "$clm" ]; then
        MONO_PATH="$deps:$build" t clm-transpiler-published mono "$work/ClmTranspilerProbe.exe" "$clm" published
        if [ -n "$fixed" ]; then MONO_PATH="$deps:$build" t clm-transpiler-fixed mono "$work/ClmTranspilerProbe.exe" "$fixed" fixed
        else echo "FAIL clm-transpiler-fixed: keel-review wrote no fixed LoadoutManagerBeta"; status=1; fi
    else
        echo "NOT RUN clm-transpiler: no workshop/keel-review/3606134711 images in the references folder"
    fi
    # The Ghost Shark editor's own launch-depth transpiler on HarmonyX's
    # reading of the game method: the published image fails as the game log
    # shows, the image the review above wrote makes the intended swap.
    ghost="$workshop/3843501029/GhostSharkEditor.dll"
    fixedghost=$(ls "$work"/review-scratch/BepInEx/cache/Keel-compat/io.github.sest-hobby.mno-loader/be708ae1*/GhostSharkEditor.dll 2>/dev/null | head -1)
    if [ -f "$ghost" ]; then
        MONO_PATH="$deps:$build" t ghost-shark-transpiler-published mono "$work/GhostSharkTranspilerProbe.exe" "$ghost" published
        if [ -n "$fixedghost" ]; then MONO_PATH="$deps:$build" t ghost-shark-transpiler-fixed mono "$work/GhostSharkTranspilerProbe.exe" "$fixedghost" fixed
        else echo "FAIL ghost-shark-transpiler-fixed: keel-review wrote no fixed GhostSharkEditor"; status=1; fi
    else
        echo "NOT RUN ghost-shark-transpiler: no workshop/library-1/3843501029/GhostSharkEditor.dll in the references folder"
    fi
    # Four JMSDF Fleet plugins' own start, up to the last hook: the published
    # images stop where the game log shows, the fixed ones get through.
    # <file>:<source hash, short>:<hooks before the published one stops>:<all hooks>
    if [ -d "$refs/workshop/keel-review/3814016483" ]; then
        for x in js_soryu_sonar_variant:d60ceb59:0:6 js_soryu_tcm:fe16f359:1:18 js_taigei_bow:88355f3c:0:12 js_taigei_fittings:ceeef709:1:18; do
            IFS=: read -r name short stops all <<< "$x"
            jpath="$deps:$build:$workshop/3380210757"
            MONO_PATH="$jpath" t "jmsdf-$name-published" mono "$work/JmsdfLookupProbe.exe" "$refs/workshop/keel-review/3814016483/$name.dll" published "$stops"
            fixedjs=$(ls "$work"/review-scratch/BepInEx/cache/Keel-compat/io.github.sest-hobby.mno-loader/"$short"*/"$name.dll" 2>/dev/null | head -1)
            if [ -n "$fixedjs" ]; then MONO_PATH="$jpath" t "jmsdf-$name-fixed" mono "$work/JmsdfLookupProbe.exe" "$fixedjs" fixed "$all"
            else echo "FAIL jmsdf-$name-fixed: keel-review wrote no fixed $name.dll"; status=1; fi
        done
    else
        echo "NOT RUN jmsdf lookups: no workshop/keel-review/3814016483 images in the references folder"
    fi
    # [CT] UNREP, [CT] Controls & Settings and Alpine's six parts: the hooks
    # and start-up checks of the published image fail as on the PC, those of
    # the image the review above wrote pass (tests/HookProbe.cs). The same
    # for four plugins of the PLA aircraft expansion pack, whose failures
    # were read from the two game builds and not seen on the PC.
    # <item>/<file>|<source hash, short>|<hooks that attach, that do not> published|fixed|<checks>
    while IFS='|' read -r image short before after probe; do
        image="$refs/workshop/keel-review/$image"; name=$(basename "$image" .dll)
        if [ ! -f "$image" ]; then echo "NOT RUN hooks-$name: not in the references folder"; continue; fi
        hpath="$deps:$build:$refs/workshop/keel-review/3839698527:$refs/workshop/keel-review/3817593145:$workshop/3380210757"
        MONO_PATH="$hpath" t "hooks-$name-published" mono "$work/HookProbe.exe" "$image" $before $(printf '!%s ' $probe)
        fixedimage=$(ls "$work"/review-scratch/BepInEx/cache/Keel-compat/io.github.sest-hobby.mno-loader/"$short"*/"$name.dll" 2>/dev/null | head -1)
        [ "$name" = UNREP ] && probe="$probe decoys"
        if [ -n "$fixedimage" ]; then MONO_PATH="$hpath" t "hooks-$name-fixed" mono "$work/HookProbe.exe" "$fixedimage" $after $probe
        else echo "FAIL hooks-$name-fixed: keel-review wrote no fixed $name.dll"; status=1; fi
    done <<'IMAGES'
3839698527/Controls.dll|3d24a34a|0 0|0 0|settings
3817593145/UNREP.dll|a839a1c4|27 0|27 0|inventory
3820576916/AlpineExteriorCameras.dll|b34a7a1a|0 0|0 0|cameras
3810611344/MV75CrewEscape.dll|c229173e|3 0|3 0|escape
3804868806/XQ58Shadow.dll|ec430b67|13 0|13 0|drone
3819522350/K5KrakenContactStrike.dll|10d4e9fd|8 0|8 0|contract
3804868806/AlpineSeaPower.dll|01b7d62b|6 1|6 1|contract
3810611344/BellSystemsFixtureTilt.dll|ec57f1dc|11 2|13 0|contract lapse
3789188689/ModBombPhysicsMod.dll|db8067c6|17 2|19 0|own-targets members jit:ModBombPhysicsMod.Patch_HardpointCheckMaxRange::Prefix
3789188689/GroundModuleTargetMod.dll|b4fc72ba|6 0|6 0|own-targets members
3789188689/ModernSensorsMod.dll|fb54c93e|0 0|0 0|finds:ModernSensorsMod.Patches::Apply:launchChaffEffect
3789188689/SubAmmunitionMod.dll|11db359c|23 0|23 0|finds:SubAmmunitionMod.SubAmmunitionPatches::Apply:GetSalvoCommands
IMAGES
else
    echo "NOT RUN keel-review: no workshop/keel-review images in the references folder"
fi
t assembly-preload-policy mono "$fork/AssemblyPolicyTests.exe" "$workshop" "$flat/Seapower-Scripts.dll"
t beta-api-regressions mono "$fork/BetaApiTests.exe" "$workshop" "$flat/Seapower-Scripts.dll"
(cd "$root" && t loader-source-contracts python3 integration/beta-anchorchain/test_source_contract.py)
[ $? -eq 0 ] || status=1
exit $status
