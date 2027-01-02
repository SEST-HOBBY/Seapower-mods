#!/usr/bin/env bash
# Builds MNO Multiplayer: MNO.Multiplayer.Core.dll (no game code) and
# MNO.Multiplayer.dll (the BepInEx plugin). It installs nothing.
#
#   integration/multiplayer/build.sh <output folder> <game libraries folder>
#
# The game libraries folder holds your own game's files, flat: from
# "Sea Power_Data/Managed": mscorlib.dll, netstandard.dll, System.dll,
# System.Core.dll, Seapower-Scripts.dll, UnityEngine.dll,
# UnityEngine.CoreModule.dll, UnityEngine.PhysicsModule.dll,
# UnityEngine.IMGUIModule.dll, UnityEngine.InputLegacyModule.dll,
# UnityEngine.TextRenderingModule.dll, UniRx.dll, Unity.Mathematics.dll,
# com.rlabrecque.steamworks.net.dll; from "BepInEx/core": BepInEx.dll,
# 0Harmony.dll. None of them is part of this repository.
#
# The compiler is Roslyn from the .NET 8 SDK: deterministic, optimised, no PDB.
# Two builds from the same inputs are byte-identical.
set -euo pipefail
if [ $# -lt 2 ]; then echo "usage: $0 <output folder> <game libraries folder>" >&2; exit 2; fi
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
mkdir -p "$1"; out=$(cd "$1" && pwd); libs=$(cd "$2" && pwd)
case "$out/" in "$here/"*) echo "Choose an output folder outside the repository." >&2; exit 2;; esac

sdk=$(dotnet --list-sdks | awk '$1 ~ /^8\./ {gsub(/[\[\]]/,"",$2); print $2"/"$1}' | tail -1)
csc="$sdk/Roslyn/bincore/csc.dll"
[ -f "$csc" ] || { echo "The .NET 8 SDK's compiler was not found." >&2; exit 2; }
common=(-nologo -noconfig -nostdlib+ -deterministic+ -optimize+ -debug- -langversion:9.0 -warnaserror+ -nullable:disable -target:library -pathmap:"$here"=/mno-multiplayer)

dotnet "$csc" "${common[@]}" -out:"$out/MNO.Multiplayer.Core.dll" \
  -r:"$libs/mscorlib.dll" -r:"$libs/netstandard.dll" -r:"$libs/System.dll" -r:"$libs/System.Core.dll" \
  "$here"/src/Core/*.cs

refs=()
for f in mscorlib netstandard System System.Core Seapower-Scripts UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule \
         UnityEngine.IMGUIModule UnityEngine.InputLegacyModule UnityEngine.TextRenderingModule UniRx Unity.Mathematics \
         com.rlabrecque.steamworks.net BepInEx 0Harmony; do
  [ -f "$libs/$f.dll" ] || { echo "Missing game library: $f.dll" >&2; exit 2; }
  refs+=(-r:"$libs/$f.dll")
done
dotnet "$csc" "${common[@]}" -out:"$out/MNO.Multiplayer.dll" "${refs[@]}" -r:"$out/MNO.Multiplayer.Core.dll" "$here"/src/Plugin/*.cs

( cd "$out" && sha256sum MNO.Multiplayer.Core.dll MNO.Multiplayer.dll )
