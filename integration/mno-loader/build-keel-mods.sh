#!/usr/bin/env bash
# Builds the Keel flavour of the SEST beta mods: SEST.RuntimeFixes.dll,
# SEST.ContactsFix.dll and SEST.IdentifyDataPaths.dll, from the same sources
# as the R16 fork flavour (integration/beta-feature-parity/runtime, ui and
# identify), and MNO.GroundWar.dll (integration/ground-war, core and dcm),
# for R.A.T.S. Keel with MNO Loader. It never installs or changes a
# game, BepInEx or Workshop file, and it changes nothing in the repository.
#
#   integration/mno-loader/build-keel-mods.sh <output folder> <MNO Loader build folder> [references folder]
#
# The MNO Loader build folder is the output of build.sh (its MNO.Compat.dll
# is what these mods call). The references folder is an extracted capture's
# references/ folder, as for build.sh; without the argument it is read from
# SEST_REFERENCES.
#
# What differs from the fork flavour (build-roslyn.ps1 / build.py):
#
# - The mods compile against Anchor Chain's own AnchorChain.dll (the captured
#   Workshop 1.3.0, c92dd936) instead of the fork's, plus MNO.Compat.dll.
# - src/KeelMods/BetaAssemblyPolicyShim.cs is added to each mod: an internal
#   AnchorChain.BetaAssemblyPolicy whose OriginalLocation calls
#   MNO.Compat.Paths.OriginalLocation. The fork's OriginalLocation is the only
#   fork-only member these sources use.
# - The sources are copied into a staging folder, and in each mod's plugin
#   file one line is added above its [ACPlugin]:
#       [ACDependency("io.github.sest-hobby.mno-compat", "1.0.0", null)]
#   Keel's planner reads [ACDependency] on an Anchor Chain plugin as a hard
#   dependency, so Keel keeps the mod out, with a reason, when the MNO Loader
#   folder (MNO Compat's BepInEx entry) is off. The script checks that the
#   staged copy is the original plus exactly that one line.
#
# The repository's source files are read, never written, so the fork flavour
# and the R16 receipts are untouched. The compiler is Roslyn from the .NET 8
# SDK with the switches build.sh uses (no standard library, no config,
# deterministic, optimised, C# 12, no PDB). Two builds from the same inputs
# are byte-identical.
set -euo pipefail

if [ $# -lt 2 ]; then echo "usage: $0 <output folder> <MNO Loader build folder> [references folder]" >&2; exit 2; fi
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
root=$(cd "$here/../.." && pwd)
beta="$root/integration/beta-feature-parity"
ground="$root/integration/ground-war"
mno=$(cd "$2" && pwd)
refs=$(cd "${3:-${SEST_REFERENCES:?give the references folder as the third argument or in SEST_REFERENCES}}" && pwd)
mkdir -p "$1"
out=$(cd "$1" && pwd)
case "$out/" in "$here/"*|"$refs/"*|"$root/"*|"$mno/"*) echo "Choose an output folder outside the repository, the capture and the MNO Loader build." >&2; exit 2;; esac

managed="$refs/managed"
core="$refs/bepinex/core"
sha() { sha256sum "$1" | cut -d' ' -f1; }

# Pinned as in build-roslyn.ps1. AnchorChain.dll is the captured Workshop
# Anchor Chain 1.3.2 (5e5724b5, pinned since 30 Nov 2026); the mods use only
# its attributes and interface, which Keel's bundled Anchor Chain also has.
declare -A pins=(
    ["managed/Noesis.NoesisGUI.dll"]=9945900638b4502ea7aea3686614edfbc8d6f6b686dfa105250342522ed5527d
    ["managed/UnityEngine.CoreModule.dll"]=4a5d7300d9ffe075e0216570689a9f090e04bbf6ace60abc69ea9401c42a0c62
    ["managed/UnityEngine.InputLegacyModule.dll"]=d4432ae56ce09d38fe07a004ee43c0a7c2b2f0676b233e54eb316fd1ab4d1808
    ["managed/UnityEngine.IMGUIModule.dll"]=7a28b268c7c561b337121675e634aaaf63af19a60ce4e9b92875cd6df8356053
    ["bepinex/core/0Harmony.dll"]=1a21cc03424fc82c3dd1346905d16494536b9595ae4162228d99fb7c285c1031
    ["bepinex/core/BepInEx.dll"]=c65b42034bc8ffb9f0b336e416dc3884e3f99fc5a5a89eb1f2ff7868412322cd
    ["bepinex/core/Mono.Cecil.dll"]=7ae470288fff4a402899c254d0a76cefef55877f5c54f96e83c797cc5bb6e2f6
    ["bepinex/plugins/AnchorChain.Preloader.dll"]=1ee1570f1e7f457ffa63c24ee4085b2cdea8069ea8cebf146de5ef027eaa3984
    ["workshop/library-1/3380210757/AnchorChain.dll"]=5e5724b511d747fbaaf4002de6ce2a60562d86b80ba84ce52fe469daa8ce5e31
)
for rel in "${!pins[@]}"; do
    [ -f "$refs/$rel" ] || { echo "Required reference missing: $rel" >&2; exit 1; }
    [ "$(sha "$refs/$rel")" = "${pins[$rel]}" ] || { echo "Uninspected reference: $rel" >&2; exit 1; }
done

# The fork flavour's reference set (build-roslyn.ps1), with Anchor Chain's
# AnchorChain.dll in place of the fork's.
names="mscorlib netstandard System System.Core System.Xml System.Numerics Seapower-Scripts Noesis.NoesisGUI UniRx UnityEngine
UnityEngine.CoreModule UnityEngine.IMGUIModule UnityEngine.InputLegacyModule UnityEngine.ParticleSystemModule Unity.Entities Unity.Collections Unity.Mathematics"
reflist=()
for n in $names; do reflist+=("managed/$n.dll"); done
reflist+=("bepinex/core/0Harmony.dll" "bepinex/core/BepInEx.dll" "bepinex/core/Mono.Cecil.dll" "bepinex/plugins/AnchorChain.Preloader.dll"
    "workshop/library-1/3380210757/AnchorChain.dll")

capture="$refs/../capture.json"
[ -f "$capture" ] || { echo "capture.json not found beside $refs" >&2; exit 1; }
declare -A captured=()
while read -r path hash; do captured["$path"]=$hash; done < <(
    awk -F'"' '/"path":/ { p = $4 } /"sha256":/ && p != "" { print p, $4; p = "" }' "$capture")
for rel in "${reflist[@]}"; do
    [ -f "$refs/$rel" ] || { echo "Required reference missing: $rel" >&2; exit 1; }
    want=${captured["references/$rel"]:-}
    [ -n "$want" ] || { echo "Reference not listed in capture.json: $rel" >&2; exit 1; }
    [ "$(sha "$refs/$rel")" = "$want" ] || { echo "Capture integrity failure: $rel" >&2; exit 1; }
done
# The game build: the capture's, which must be one data/game-builds.json
# lists (the one place a reviewed build is added), and the file itself.
target=$(grep -o '"native_sha256": *"[0-9a-f]*"' "$capture" | grep -o '[0-9a-f]\{64\}')
grep -q "\"seapower_scripts_sha256\": *\"$target\"" "$root/data/game-builds.json" ||
    { echo "The capture's game build ($target) is not in data/game-builds.json." >&2; exit 1; }
[ "$(sha "$refs/managed/Seapower-Scripts.dll")" = "$target" ] || { echo "Capture integrity failure: managed/Seapower-Scripts.dll" >&2; exit 1; }

# MNO.Compat.dll must be the one its own build receipt names.
compat="$mno/MNO.Compat.dll"
[ -f "$compat" ] && [ -f "$mno/build-receipt.json" ] || { echo "Give the folder build.sh wrote (MNO.Compat.dll and build-receipt.json)." >&2; exit 1; }
compat_sha=$(sha "$compat")
grep -q "\"MNO.Compat.dll\": \"$compat_sha\"" "$mno/build-receipt.json" || { echo "MNO.Compat.dll does not match its build receipt." >&2; exit 1; }

command -v dotnet >/dev/null || { echo "dotnet (a .NET 8 or newer SDK) is required." >&2; exit 1; }
sdk=$(dotnet --list-sdks | awk '$1 ~ /^([89]|[1-9][0-9])\./ { v = $1; p = $2 } END { gsub(/[\[\]]/, "", p); if (v != "") print p "/" v }')
[ -n "$sdk" ] && [ -f "$sdk/Roslyn/bincore/csc.dll" ] || { echo "No .NET 8+ SDK with Roslyn found (dotnet --list-sdks)." >&2; exit 1; }
csc() { dotnet "$sdk/Roslyn/bincore/csc.dll" "$@"; }
compiler_version=$(csc -version 2>/dev/null | head -1)

refargs=()
for rel in "${reflist[@]}"; do refargs+=("-r:$refs/$rel"); done
refargs+=("-r:$compat")
stage="$out/.stage"
rm -rf "$stage" "$out/generated"
mkdir -p "$stage" "$out/generated"
switches=(-nostdlib -noconfig -deterministic -optimize+ -debug- -langversion:12 -platform:anycpu -nologo -warn:4
    "-pathmap:$root=/mno,$stage=/mno/stage,$out=/out")

dependency='[ACDependency("io.github.sest-hobby.mno-compat", "1.0.0", null)]'
shim="$here/src/KeelMods/BetaAssemblyPolicyShim.cs"
sorted() { LC_ALL=C sort; }

# Copies one source folder into the stage; in its plugin file, adds the
# dependency line above the [ACPlugin("<guid>" line, with the same indent.
stage_folder() {
    local folder=$1 plugin=$2 guid=$3 from=${4:-$beta}
    mkdir -p "$stage/$folder"
    local f
    for f in "$from/$folder"/*.cs; do cp "$f" "$stage/$folder/"; done
    local src="$from/$folder/$plugin" dst="$stage/$folder/$plugin"
    [ "$(grep -c "^[[:space:]]*\[ACPlugin(\"$guid\"" "$src")" -eq 1 ] || { echo "Expected one [ACPlugin(\"$guid\" in $folder/$plugin." >&2; exit 1; }
    ! grep -q "ACDependency" "$src" || { echo "$folder/$plugin already declares an ACDependency; review the Keel flavour." >&2; exit 1; }
    awk -v guid="$guid" -v dep="$dependency" '
        index($0, "[ACPlugin(\"" guid "\"") { match($0, /^[[:space:]]*/); print substr($0, 1, RLENGTH) dep }
        { print }' "$src" > "$dst"
    # The staged copy is the original plus that one line.
    [ "$(diff "$src" "$dst" | grep -c '^[<>]')" -eq 1 ] && [ "$(diff "$src" "$dst" | grep -c '^> *\[ACDependency("io.github.sest-hobby.mno-compat", "1.0.0", null)\]$')" -eq 1 ] ||
        { echo "Staging $folder/$plugin changed more than the dependency line." >&2; exit 1; }
}
stage_folder runtime RuntimeFixesMod.cs io.github.sest-hobby.runtime-fixes
stage_folder ui ContactsFix.cs io.github.sest-hobby.contacts-input-fix
stage_folder identify IdentifyDataPaths.cs io.github.sest-hobby.identify-data-paths
stage_folder dcm Plugin.cs io.github.sest-hobby.ground-war "$ground"
mkdir -p "$stage/core"; cp "$ground"/core/*.cs "$stage/core/"

# Runtime first: the other two pin its hash, as in the fork flavour.
mapfile -t runtime_src < <(ls "$stage"/runtime/*.cs | sorted)
csc "${switches[@]}" -target:library "-out:$out/SEST.RuntimeFixes.dll" "${refargs[@]}" "${runtime_src[@]}" "$shim"
runtime_sha=$(sha "$out/SEST.RuntimeFixes.dll")
pins_file() {
    local path="$out/generated/$1.Pins.cs"
    printf 'namespace %s { internal static class BuildPins { internal const string RuntimeSha256 = "%s"; } }\n' "$1" "$runtime_sha" > "$path"
    echo "$path"
}
ui_pins=$(pins_file Sest.UiFixes)
identify_pins=$(pins_file Sest.IdentifyDataPaths)
mapfile -t ui_src < <(ls "$stage"/ui/*.cs | sorted)
csc "${switches[@]}" -target:library "-out:$out/SEST.ContactsFix.dll" "${refargs[@]}" "${ui_src[@]}" "$ui_pins" "$shim"
mapfile -t identify_src < <(ls "$stage"/identify/*.cs | sorted)
csc "${switches[@]}" -target:library "-out:$out/SEST.IdentifyDataPaths.dll" "${refargs[@]}" "${identify_src[@]}" "$identify_pins" "$shim"
# The ground war uses the Runtime's own classes (InternalsVisibleTo), the shim's too.
ground_pins=$(pins_file Mno.Ground)
mapfile -t ground_src < <(ls "$stage"/core/*.cs "$stage"/dcm/*.cs | sorted)
csc "${switches[@]}" -target:library "-out:$out/MNO.GroundWar.dll" "${refargs[@]}" "-r:$out/SEST.RuntimeFixes.dll" "${ground_src[@]}" "$ground_pins"
rm -rf "$stage"

outputs=(SEST.RuntimeFixes.dll SEST.ContactsFix.dll SEST.IdentifyDataPaths.dll MNO.GroundWar.dll)
{
    printf '{\n  "format": 1,\n  "flavour": "keel",\n  "status": "compiled-not-gameplay-verified",\n'
    printf '  "target_game_sha256": "%s",\n' "$target"
    printf '  "compiler": "Roslyn %s (dotnet SDK %s; C# 12, deterministic, optimised, no standard library)",\n' "$compiler_version" "$(basename "$sdk")"
    printf '  "dependency_line": "%s",\n' "${dependency//\"/\\\"}"
    printf '  "files": {\n'
    i=0; for n in "${outputs[@]}"; do i=$((i+1)); sep=","; [ $i -eq ${#outputs[@]} ] && sep=""; printf '    "%s": "%s"%s\n' "$n" "$(sha "$out/$n")" "$sep"; done
    printf '  },\n  "mno_compat_sha256": "%s",\n' "$compat_sha"
    printf '  "references": {\n'
    i=0; for rel in "${reflist[@]}"; do i=$((i+1)); printf '    "%s": "%s",\n' "$rel" "$(sha "$refs/$rel")"; done
    printf '    "MNO.Compat.dll": "%s"\n' "$compat_sha"
    printf '  },\n  "source_files": {\n'
    mapfile -t all < <( { ls "$beta"/runtime/*.cs "$beta"/ui/*.cs "$beta"/identify/*.cs "$ground"/core/*.cs "$ground"/dcm/*.cs; echo "$shim"; echo "$here/build-keel-mods.sh"; } | sorted | uniq)
    i=0; for f in "${all[@]}"; do i=$((i+1)); sep=","; [ $i -eq ${#all[@]} ] && sep=""; printf '    "%s": "%s"%s\n' "${f#$root/}" "$(sha "$f")" "$sep"; done
    printf '  }\n}\n'
} > "$out/build-receipt.json"

for n in "${outputs[@]}"; do printf '%-27s %s\n' "$n" "$(sha "$out/$n")"; done
echo "Keel flavour built in $out. Nothing was installed."
