#!/usr/bin/env bash
# Builds MNO Loader (MNO.Compat.dll and MNO.Preparer.dll) from captured Sea
# Power references of a build data/game-builds.json lists. It never installs or changes a game,
# BepInEx or Workshop file.
#
#   integration/mno-loader/build.sh <output folder> [references folder]
#
# The references folder is an extracted capture's references/ folder (with
# managed/, bepinex/core/ and workshop/); without the argument it is read
# from SEST_REFERENCES. Every reference is checked against the
# capture's capture.json (one folder up) and the key ones against the hashes
# pinned below, as build-roslyn.ps1 does.
#
# The compiler is Roslyn from the .NET 8 SDK (dotnet), with the same switches
# as build-roslyn.ps1: no standard library, no config, deterministic,
# optimised, C# 12, against the game's own Mono profile. Two builds from the
# same inputs give byte-identical DLLs. The claim generator runs on mono.
set -euo pipefail

if [ $# -lt 1 ]; then echo "usage: $0 <output folder> [references folder]" >&2; exit 2; fi
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
root=$(cd "$here/../.." && pwd)
fork="$root/integration/beta-anchorchain/source"
refs=$(cd "${2:-${SEST_REFERENCES:?give the references folder as the second argument or in SEST_REFERENCES}}" && pwd)
mkdir -p "$1"
out=$(cd "$1" && pwd)
case "$out/" in "$here/"*|"$refs/"*|"$root/"*) echo "Choose an output folder outside the repository and the capture." >&2; exit 2;; esac

managed="$refs/managed"
core="$refs/bepinex/core"

sha() { sha256sum "$1" | cut -d' ' -f1; }

# Pinned as in build-roslyn.ps1.
declare -A pins=(
    ["managed/Noesis.NoesisGUI.dll"]=9945900638b4502ea7aea3686614edfbc8d6f6b686dfa105250342522ed5527d
    ["managed/UnityEngine.CoreModule.dll"]=4a5d7300d9ffe075e0216570689a9f090e04bbf6ace60abc69ea9401c42a0c62
    ["managed/UnityEngine.InputLegacyModule.dll"]=d4432ae56ce09d38fe07a004ee43c0a7c2b2f0676b233e54eb316fd1ab4d1808
    ["managed/UnityEngine.IMGUIModule.dll"]=7a28b268c7c561b337121675e634aaaf63af19a60ce4e9b92875cd6df8356053
    ["bepinex/core/0Harmony.dll"]=1a21cc03424fc82c3dd1346905d16494536b9595ae4162228d99fb7c285c1031
    ["bepinex/core/BepInEx.dll"]=c65b42034bc8ffb9f0b336e416dc3884e3f99fc5a5a89eb1f2ff7868412322cd
    ["bepinex/core/Mono.Cecil.dll"]=7ae470288fff4a402899c254d0a76cefef55877f5c54f96e83c797cc5bb6e2f6
)
for rel in "${!pins[@]}"; do
    [ -f "$refs/$rel" ] || { echo "Required reference missing: $rel" >&2; exit 1; }
    [ "$(sha "$refs/$rel")" = "${pins[$rel]}" ] || { echo "Uninspected reference: $rel" >&2; exit 1; }
done

# The same reference set as build-roslyn.ps1 (Unity's Mono profile), less
# the Anchor Chain preloader, which MNO Loader does not use.
names="mscorlib netstandard System System.Core System.Xml System.Numerics Seapower-Scripts Noesis.NoesisGUI UnityEngine
UnityEngine.CoreModule UnityEngine.IMGUIModule UnityEngine.InputLegacyModule UnityEngine.ParticleSystemModule"
reflist=()
for n in $names; do reflist+=("managed/$n.dll"); done
reflist+=("bepinex/core/0Harmony.dll" "bepinex/core/BepInEx.dll" "bepinex/core/Mono.Cecil.dll")

# Each reference against the capture's own record of it.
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

command -v dotnet >/dev/null || { echo "dotnet (a .NET 8 or newer SDK) is required." >&2; exit 1; }
command -v mono >/dev/null || { echo "mono is required to run the claim generator." >&2; exit 1; }
sdk=$(dotnet --list-sdks | awk '$1 ~ /^([89]|[1-9][0-9])\./ { v = $1; p = $2 } END { gsub(/[\[\]]/, "", p); if (v != "") print p "/" v }')
[ -n "$sdk" ] && [ -f "$sdk/Roslyn/bincore/csc.dll" ] || { echo "No .NET 8+ SDK with Roslyn found (dotnet --list-sdks)." >&2; exit 1; }
csc() { dotnet "$sdk/Roslyn/bincore/csc.dll" "$@"; }
compiler_version=$(dotnet "$sdk/Roslyn/bincore/csc.dll" -version 2>/dev/null | head -1)

generated="$out/generated"
stage="$out/.stage1"
rm -rf "$stage"
mkdir -p "$generated" "$stage"
printf 'global using System;\nglobal using System.IO;\nglobal using System.Linq;\nglobal using System.Collections.Generic;\n' > "$generated/GlobalUsings.cs"

refargs=()
for rel in "${reflist[@]}"; do refargs+=("-r:$refs/$rel"); done
switches=(-nostdlib -noconfig -deterministic -optimize+ -debug- -langversion:12 -platform:anycpu -nologo -warn:4
    "-pathmap:$root=/mno,$out=/out")

sorted() { LC_ALL=C sort; }

# MNO.Compat: the five bridge partials, linked unchanged from the R16 fork,
# plus MNO's own bridges (the campaign add-ons' among them), Paths and the plugin entry.
mapfile -t compat_src < <( { ls "$fork"/BetaCompatibilityCalls*.cs; ls "$here"/src/Compat/*.cs; } | sorted)
[ ${#compat_src[@]} -eq 10 ] || { echo "Expected 5 linked bridge files and 5 MNO Compat files, found ${#compat_src[@]}." >&2; exit 1; }
csc "${switches[@]}" -target:library "-out:$out/MNO.Compat.dll" "${refargs[@]}" "${compat_src[@]}" "$generated/GlobalUsings.cs"
compat_sha=$(sha "$out/MNO.Compat.dll")
printf 'namespace MNO.Loader { internal static class BuildPins { internal const string CompatSha256 = "%s"; } }\n' "$compat_sha" > "$generated/BuildPins.g.cs"

# MNO.Preparer: the R16 policy and adapter files, linked unchanged (the
# loader loop, the BepInEx runner and the bridges stay out), plus MNO's own.
linked=(AssemblyPolicy.cs AssemblyPolicy.Companions.cs AssemblyPolicy.Duplicates.cs AssemblyPolicy.GameBuilds.cs StartupPolicy.cs WorkshopBepInPolicy.cs)
mapfile -t preparer_src < <( { for f in "${linked[@]}"; do echo "$fork/$f"; done; ls "$fork"/AssemblyAdapters*.cs; ls "$here"/src/Preparer/*.cs; } | sorted)
[ "$(ls "$fork"/AssemblyAdapters*.cs | wc -l)" -eq 12 ] || { echo "Expected the 12 R16 adapter files." >&2; exit 1; }
preparer_refs=("${refargs[@]}" "-r:$out/MNO.Compat.dll")

# Stage 1: the same sources without claims, to read the claim table from.
csc "${switches[@]}" -target:library "-out:$stage/MNO.Preparer.dll" "${preparer_refs[@]}" "${preparer_src[@]}" \
    "$generated/GlobalUsings.cs" "$generated/BuildPins.g.cs"
cp "$out/MNO.Compat.dll" "$stage/"
csc "${switches[@]}" -target:exe "-out:$stage/ClaimGen.exe" "${refargs[@]}" "$here/tools/ClaimGen.cs"
deps="$stage/deps"
mkdir -p "$deps"
for f in "$managed"/*.dll "$core"/*.dll; do
    case "$(basename "$f")" in mscorlib.dll|netstandard.dll|System.dll|System.*.dll|Mono.Security.dll|Microsoft.Win32.Registry.dll) ;;
        *) ln -sf "$f" "$deps/";; esac
done
MONO_PATH="$deps" mono "$stage/ClaimGen.exe" "$stage/MNO.Preparer.dll" "$generated/Claims.g.cs"

# Final MNO.Preparer.dll with its Keel.Claim lines.
csc "${switches[@]}" -target:library "-out:$out/MNO.Preparer.dll" "${preparer_refs[@]}" "${preparer_src[@]}" \
    "$generated/GlobalUsings.cs" "$generated/BuildPins.g.cs" "$generated/Claims.g.cs"
rm -rf "$stage"

# The mod folder's _info.ini: the folder title is the name Keel gives the
# preparer in its report and notes.
cp "$here/_info.ini" "$out/_info.ini"

# The licence notices travel with the DLLs: MNO Loader's own, and the R16
# fork's for the files linked from integration/beta-anchorchain/source.
cp "$here/LICENSE.md" "$out/LICENSE.md"
cp "$root/integration/beta-anchorchain/LICENSE.md" "$out/LICENSE-beta-anchorchain.md"

# Receipt, byte-reproducible (no time stamp).
{
    printf '{\n  "format": 1,\n  "status": "compiled-not-gameplay-verified",\n'
    printf '  "target_game_sha256": "%s",\n' "$target"
    printf '  "compiler": "Roslyn %s (dotnet SDK %s; C# 12, deterministic, optimised, no standard library)",\n' "$compiler_version" "$(basename "$sdk")"
    printf '  "files": {\n    "MNO.Compat.dll": "%s",\n    "MNO.Preparer.dll": "%s",\n' "$compat_sha" "$(sha "$out/MNO.Preparer.dll")"
    printf '    "_info.ini": "%s",\n    "LICENSE.md": "%s",\n    "LICENSE-beta-anchorchain.md": "%s"\n  },\n' \
        "$(sha "$out/_info.ini")" "$(sha "$out/LICENSE.md")" "$(sha "$out/LICENSE-beta-anchorchain.md")"
    printf '  "claims": %s,\n' "$(grep -c '"Keel.Claim"' "$generated/Claims.g.cs")"
    printf '  "references": {\n'
    i=0; for rel in "${reflist[@]}"; do i=$((i+1)); sep=","; [ $i -eq ${#reflist[@]} ] && sep=""; printf '    "%s": "%s"%s\n' "$rel" "$(sha "$refs/$rel")" "$sep"; done
    printf '  },\n  "source_files": {\n'
    mapfile -t all < <(printf '%s\n' "${compat_src[@]}" "${preparer_src[@]}" "$here/tools/ClaimGen.cs" "$here/build.sh" "$root/data/game-builds.json" "$here/_info.ini" "$here/LICENSE.md" "$root/integration/beta-anchorchain/LICENSE.md" | sorted | uniq)
    i=0; for f in "${all[@]}"; do i=$((i+1)); sep=","; [ $i -eq ${#all[@]} ] && sep=""; printf '    "%s": "%s"%s\n' "${f#$root/}" "$(sha "$f")" "$sep"; done
    printf '  }\n}\n'
} > "$out/build-receipt.json"

echo "MNO.Compat.dll    $compat_sha"
echo "MNO.Preparer.dll  $(sha "$out/MNO.Preparer.dll")"
echo "Built in $out. Nothing was installed."
