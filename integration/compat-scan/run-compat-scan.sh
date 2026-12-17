#!/usr/bin/env bash
# MNO's static compatibility scan of the code mods a release requires.
#
#   integration/compat-scan/run-compat-scan.sh <scratch> <references> <REQUIRED-ITEMS.txt> [DynamicCampaignMod.dll] [--out-doc FILE]
#
# <references> is an extracted capture's references/ folder (managed/ =
# the game, bepinex/core, bepinex/plugins, workshop/library-1 = the Workshop
# items as captured, workshop/keel-review = newer items reviewed for Keel).
# REQUIRED-ITEMS.txt is the release's list (a comma-separated line of ids,
# then FULL LIST with names). Every required item with a DLL in the capture is scanned, the
# keel-review copy when there is one; DCM is the image given (default: the
# capture's); MNO Loader is the build in <references>/../mno-loader-build.
# Output in <scratch>/out (TSVs, COMPAT-SCAN.md) and the audit
# (<scratch>/COMPAT-AUDIT.md, or --out-doc), which joins the scan with the
# adapters and reviewed pins in this repository. Nothing in the repository,
# the capture or the game changes.
set -euo pipefail
if [ $# -lt 3 ]; then echo "usage: $0 <scratch> <references> <REQUIRED-ITEMS.txt> [DynamicCampaignMod.dll] [--out-doc FILE]" >&2; exit 2; fi
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
root=$(cd "$here/../.." && pwd)
mkdir -p "$1"; work=$(cd "$1" && pwd)
refs=$(cd "$2" && pwd)
required=$(readlink -f "$3"); shift 3
dcm=""; doc="$work/COMPAT-AUDIT.md"
while [ $# -gt 0 ]; do
    case "$1" in --out-doc) doc=$(readlink -f "$2"); shift 2;; *) dcm=$(readlink -f "$1"); shift;; esac
done
case "$work/" in "$root/"*|"$refs/"*) echo "Choose a scratch folder outside the repository and the capture." >&2; exit 2;; esac
lib="$refs/workshop/library-1"; review="$refs/workshop/keel-review"
dcm=${dcm:-$lib/3813157776/DynamicCampaignMod.dll}
sdk=$(dotnet --list-sdks | awk '$1 ~ /^([89]|[1-9][0-9])\./ { v = $1; p = $2 } END { gsub(/[\[\]]/, "", p); if (v != "") print p "/" v }')
mono45=/usr/lib/mono/4.5

# The scanner (Mono.Cecil from the capture's BepInEx core).
mkdir -p "$work/bin"
dotnet "$sdk/Roslyn/bincore/csc.dll" -nologo -langversion:12 -optimize+ -target:exe -out:"$work/bin/CompatScan.exe" -nostdlib \
    -r:$mono45/mscorlib.dll -r:$mono45/System.dll -r:$mono45/System.Core.dll -r:$mono45/Facades/netstandard.dll \
    -r:"$refs/bepinex/core/Mono.Cecil.dll" "$here/CompatScan.cs"
cp "$refs"/bepinex/core/Mono.Cecil*.dll "$work/bin/"

# The scan root: one folder per required item that carries code.
scan="$work/root"; rm -rf "$scan"; mkdir -p "$scan"
# The comma-separated line of ids (the one the game's dependency field takes).
ids=$(grep -E '^[0-9]{6,}(,[0-9]{6,})+$' "$required" | head -1 | tr ',' ' ')
[ -n "$ids" ] || { echo "No comma-separated id line in $required." >&2; exit 2; }
# The release's own item ("... FOR WORKSHOP ITEM <id>" in the heading) is scanned too.
self=$(grep -oE 'WORKSHOP ITEM [0-9]+' "$required" | head -1 | grep -oE '[0-9]+' || true)
ids="$ids $self"
for id in $ids; do
    src=""
    if [ -d "$review/$id" ]; then src="$review/$id"; elif [ -d "$lib/$id" ]; then src="$lib/$id"; fi
    [ -n "$src" ] || continue
    [ -n "$(find -L "$src" -iname '*.dll' -print -quit)" ] || continue
    if [ "$id" = 3813157776 ]; then mkdir -p "$scan/$id"; ln -s "$dcm" "$scan/$id/DynamicCampaignMod.dll"; else ln -s "$src" "$scan/$id"; fi
done
[ -d "$refs/../mno-loader-build" ] && ln -s "$(cd "$refs/../mno-loader-build" && pwd)" "$scan/MNO-Loader-3857664985"
echo "scanning $(ls "$scan" | wc -l) items; DCM $(sha256sum "$dcm" | cut -c1-8)"

rm -rf "$work/out"
mono "$work/bin/CompatScan.exe" --game "$refs/managed" --ref "$refs/bepinex/core" --ref "$refs/bepinex/plugins" \
    --ref "$refs/../mno-loader-build" --out "$work/out" --label "$(basename "$refs")" "$scan"
python3 "$here/audit.py" "$work/out" "$required" "$doc"
