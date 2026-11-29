#!/usr/bin/env bash
# Builds and runs the MNO Loader preparer tests, and the R16 fork's own
# assembly-preload-policy, beta-api-regressions and loader-source-contracts
# groups, which show the fork is unchanged.
#
#   integration/mno-loader/tests/run-tests.sh <MNO build folder> <scratch folder> [references folder]
#
# The MNO build folder is the output of build.sh. Everything this script
# makes goes into the scratch folder; nothing in the repository changes.
set -uo pipefail
if [ $# -lt 2 ]; then echo "usage: $0 <MNO build folder> <scratch folder> [references folder]" >&2; exit 2; fi
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
root=$(cd "$here/../../.." && pwd)
build=$(cd "$1" && pwd)
mkdir -p "$2"; work=$(cd "$2" && pwd)
refs=$(cd "${3:-${SEST_REFERENCES:?give the references folder as the third argument or in SEST_REFERENCES}}" && pwd)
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
for n in mscorlib netstandard System System.Core System.Xml System.Numerics Seapower-Scripts Noesis.NoesisGUI UnityEngine \
    UnityEngine.CoreModule UnityEngine.IMGUIModule UnityEngine.InputLegacyModule UnityEngine.ParticleSystemModule; do refargs+=("-r:$managed/$n.dll"); done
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
# The MNO tests reference only the base class library and Cecil.
csc "${switches[@]}" -target:exe "-out:$work/PreparerTests.exe" "${refargs[@]}" "$here/PreparerTests.cs"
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
    grep -E "^FAIL|checks passed|checks: |MNO Loader preparer checks|^pass [0-9]|Ran [0-9]+ tests|^OK|^FAILED" "$log" | head -${LINES_PER:-40} | sed 's/^/    /'
}
export MONO_PATH="$deps:$fork"
t mno-loader-preparer mono "$work/PreparerTests.exe" "$build" "$fork/AnchorChain.dll" "$refs" "$work/scratch" "$probes"
t assembly-preload-policy mono "$fork/AssemblyPolicyTests.exe" "$workshop" "$flat/Seapower-Scripts.dll"
t beta-api-regressions mono "$fork/BetaApiTests.exe" "$workshop" "$flat/Seapower-Scripts.dll"
(cd "$root" && t loader-source-contracts python3 integration/beta-anchorchain/test_source_contract.py)
[ $? -eq 0 ] || status=1
exit $status
