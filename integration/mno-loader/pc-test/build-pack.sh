#!/usr/bin/env bash
# Builds the MNO Keel PC test pack: the owner's step-by-step test of MNO
# Loader on a local build of R.A.T.S. Keel with the preparer hook patch.
#
#   integration/mno-loader/pc-test/build-pack.sh [output folder] [references folder] [Keel source folder] [patch file]
#
# Defaults: /tmp/claude-0/work/keel-test-pack, $SEST_REFERENCES or
# /tmp/claude-0/refs/references, $KEEL_SOURCE or
# /tmp/claude-0/keel-src/SeaPowerKeel, and
# /mnt/project-files/mno/keel/keel-preparer-hook.patch.
#
# It writes <output>/MNO-Keel-PC-Test/ (the pack), <output>/MNO-Keel-PC-Test.zip
# and <output>/MNO-Keel-PC-Test.zip.sha256.txt; <output>/build/ holds the MNO
# Loader and Keel-mods builds it packs.
#
# The pack carries no Keel binary and no Keel source file: only the patch,
# and the scripts that download Keel's public source on the owner's PC and
# build it there. The Keel source folder is used here only to compute the
# commit and tree ids the scripts check (in a throw-away clone), and the
# script stops if any pack file has the bytes of a file in Keel's tree or of
# a captured Keel Workshop file.
set -euo pipefail

here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
loader=$(cd "$here/.." && pwd)
root=$(cd "$loader/../.." && pwd)
out=${1:-/tmp/claude-0/work/keel-test-pack}
refs=${2:-${SEST_REFERENCES:-/tmp/claude-0/refs/references}}
keelsrc=${3:-${KEEL_SOURCE:-/tmp/claude-0/keel-src/SeaPowerKeel}}
patch=${4:-/mnt/project-files/mno/keel/keel-preparer-hook.patch}
mkdir -p "$out"; out=$(cd "$out" && pwd)
refs=$(cd "$refs" && pwd); keelsrc=$(cd "$keelsrc" && pwd)
case "$out/" in "$root/"*|"$refs/"*|"$keelsrc/"*) echo "Choose an output folder outside the repository, the capture and the Keel source." >&2; exit 2;; esac
[ -f "$patch" ] || { echo "Patch not found: $patch" >&2; exit 1; }

repository=https://github.com/struckl/SeaPowerKeel.git
base_commit=9bcb35e4c8e0f1aa4f36c39e48de816bbdf371b0
test_version=0.8.900
informational_version=0.8.900-local-mno-test
name=MNO-Keel-PC-Test
pack="$out/$name"
build="$out/build"
sha() { sha256sum "$1" | cut -d' ' -f1; }

# 1. The MNO DLLs.
rm -rf "$build"; mkdir -p "$build"
"$loader/build.sh" "$build/mno-loader" "$refs"
"$loader/build-keel-mods.sh" "$build/keel-mods" "$build/mno-loader" "$refs"

# 2. The ids the owner's PC checks, from a throw-away clone: the base commit
#    and tree, the tree after git am, the number of patch commits and the
#    .NET SDK Keel's global.json asks for.
scratch=$(mktemp -d "$out/.keel-ids.XXXXXX")
trap 'rm -rf "$scratch"' EXIT
git clone -q --no-checkout "$keelsrc" "$scratch/k"
git -C "$scratch/k" -c advice.detachedHead=false checkout -q --detach "$base_commit"
base_tree=$(git -C "$scratch/k" rev-parse 'HEAD^{tree}')
sdk=$(git -C "$scratch/k" show "$base_commit:global.json" | python3 -I -c 'import json,sys; print(json.load(sys.stdin)["sdk"]["version"])')
git -C "$scratch/k" -c user.name='MNO Keel test' -c user.email=mno-keel-test@localhost -c commit.gpgsign=false am -q "$patch"
patched_tree=$(git -C "$scratch/k" rev-parse 'HEAD^{tree}')
patch_commits=$(git -C "$scratch/k" rev-list --count "$base_commit..HEAD")
[ -z "$(git -C "$scratch/k" status --porcelain)" ] || { echo "git am left changes in the clone." >&2; exit 1; }
if git -C "$keelsrc" rev-parse -q --verify mno-preparer-hook >/dev/null; then
    branch_tree=$(git -C "$keelsrc" rev-parse 'mno-preparer-hook^{tree}')
    [ "$branch_tree" = "$patched_tree" ] || { echo "The patch gives tree $patched_tree, the mno-preparer-hook branch has $branch_tree." >&2; exit 1; }
fi
mapfile -t keel_hashes < <(find "$scratch/k" -path "$scratch/k/.git" -prune -o -type f -print0 | xargs -0 sha256sum | cut -d' ' -f1 | sort -u)
[ ${#keel_hashes[@]} -gt 100 ] || { echo "Keel's tree was not read." >&2; exit 1; }
rm -rf "$scratch"; trap - EXIT

# 3. The pack folder.
rm -rf "$pack" "$out/$name.zip" "$out/$name.zip.sha256.txt"
mkdir -p "$pack/keel-patch" "$pack/payload/MNO-Loader" "$pack/payload/MNO-SEST-Keel/plugins" "$pack/payload/receipts"
crlf() { sed -e 's/\r$//' -e 's/$/\r/' "$1" > "$2"; }
for f in README-FIRST-KEEL.txt PLAYTEST-CHECKLIST-KEEL.txt PLAYTEST-NOTES-TEMPLATE.txt MNO-Keel-Common.ps1 \
    1-Build-Keel.cmd 1-Build-Keel.ps1 2-Install-MNO-on-Keel.cmd 2-Install-MNO-on-Keel.ps1 \
    3-Collect-Keel-Results.cmd 3-Collect-Keel-Results.ps1 4-Restore-R16.cmd 4-Restore-R16.ps1; do
    crlf "$here/$f" "$pack/$f"
done
cp "$patch" "$pack/keel-patch/keel-preparer-hook.patch"
for f in MNO.Preparer.dll MNO.Compat.dll _info.ini LICENSE.md LICENSE-beta-anchorchain.md; do cp "$build/mno-loader/$f" "$pack/payload/MNO-Loader/$f"; done
for f in SEST.RuntimeFixes.dll SEST.ContactsFix.dll SEST.IdentifyDataPaths.dll; do cp "$build/keel-mods/$f" "$pack/payload/MNO-SEST-Keel/plugins/$f"; done
# plugins\ as in the SEST pack: each mod takes the folder above its own as its
# pack (MNO-SEST-Keel, a mod-list row) and reads plugins\sest_runtime.ini there.
crlf "$here/sest-keel-info.ini" "$pack/payload/MNO-SEST-Keel/_info.ini"
cp "$build/mno-loader/build-receipt.json" "$pack/payload/receipts/mno-loader-build-receipt.json"
cp "$build/keel-mods/build-receipt.json" "$pack/payload/receipts/keel-mods-build-receipt.json"

# No Keel bytes in the pack.
mapfile -t ws_hashes < <(find "$refs/workshop" -path '*/3835527459/*' -type f -exec sha256sum {} + | cut -d' ' -f1 | sort -u)
for f in $(cd "$pack" && find . -type f | sort); do
    case "$(basename "$f")" in SeaPowerKeel*|KeelSetup*|KeelWatcher*|*.keel.bin|*.cs|*.csproj|*.props) echo "Keel-like file in the pack: $f" >&2; exit 1;; esac
    h=$(sha "$pack/$f")
    if printf '%s\n' "${keel_hashes[@]}" | grep -qx "$h"; then echo "$f has the bytes of a file in Keel's source tree." >&2; exit 1; fi
    if printf '%s\n' "${ws_hashes[@]}" | grep -qx "$h"; then echo "$f has the bytes of a captured Keel Workshop file." >&2; exit 1; fi
done
grep -q $'\r$' "$pack/1-Build-Keel.ps1" || { echo "CRLF conversion failed." >&2; exit 1; }

# 4. pack-manifest.json: what the scripts check, and the hash of every file.
preparer_id=$(sed -n 's/.*public const string Id = "\([^"]*\)".*/\1/p' "$loader/src/Preparer/Preparer.cs")
[ -n "$preparer_id" ] || { echo "Preparer id not found." >&2; exit 1; }
repo_commit=$(git -C "$root" rev-parse HEAD)
repo_dirty=false; [ -z "$(git -C "$root" status --porcelain)" ] || repo_dirty=true
python3 -I - "$pack" <<PY
import hashlib, json, os, sys
pack = sys.argv[1]
files = {}
for d, _, names in os.walk(pack):
    for n in names:
        p = os.path.join(d, n)
        rel = os.path.relpath(p, pack).replace(os.sep, '/')
        files[rel] = hashlib.sha256(open(p, 'rb').read()).hexdigest()
files = dict(sorted(files.items()))
manifest = {
    "format": 1,
    "pack": "$name",
    "status": "offline-tested-not-gameplay-verified",
    "built_from": {"repository_commit": "$repo_commit", "uncommitted_changes": "$repo_dirty" == "true"},
    "target_game_sha256": "ea653e49632dbaaad16d33b9c51d79b3eec420e7c41954dbcd09d19157beb65a",
    "keel": {
        "repository": "$repository",
        "base_commit": "$base_commit",
        "base_tree": "$base_tree",
        "patch": "keel-patch/keel-preparer-hook.patch",
        "patch_sha256": files["keel-patch/keel-preparer-hook.patch"],
        "patch_commits": $patch_commits,
        "patched_tree": "$patched_tree",
        "sdk": "$sdk",
        "test_version": "$test_version",
        "informational_version": "$informational_version",
    },
    "preparer": {"id": "$preparer_id", "file": "payload/MNO-Loader/MNO.Preparer.dll", "sha256": files["payload/MNO-Loader/MNO.Preparer.dll"]},
    "loader_files": sorted(k for k in files if k.startswith("payload/MNO-Loader/")),
    "sest_files": sorted(k for k in files if k.startswith("payload/MNO-SEST-Keel/")),
    "files": files,
}
with open(os.path.join(pack, "pack-manifest.json"), "w", newline="\n") as f:
    json.dump(manifest, f, indent=2)
    f.write("\n")
PY
(cd "$pack" && find . -type f ! -name SHA256SUMS.txt | sed 's|^\./||' | LC_ALL=C sort | xargs -d '\n' sha256sum | sed 's/$/\r/') > "$pack/SHA256SUMS.txt"

# 5. The ZIP, with the pack folder at its root, sorted and dated at the
#    repository commit, so the same inputs give the same bytes.
epoch=$(git -C "$root" log -1 --format=%ct)
python3 -I - "$out" "$name" "$epoch" <<'PY'
import io, os, sys, time, zipfile, hashlib
out, name, epoch = sys.argv[1], sys.argv[2], int(sys.argv[3])
root = os.path.join(out, name)
when = max(time.gmtime(epoch)[:6], (1980, 1, 1, 0, 0, 0))
paths = sorted(os.path.relpath(os.path.join(d, n), root).replace(os.sep, '/') for d, _, ns in os.walk(root) for n in ns)
buf = io.BytesIO()
with zipfile.ZipFile(buf, 'w') as z:
    for rel in paths:
        info = zipfile.ZipInfo(name + '/' + rel, date_time=when)
        info.compress_type = zipfile.ZIP_DEFLATED
        info.create_system = 0
        info.external_attr = 0x20
        z.writestr(info, open(os.path.join(root, rel), 'rb').read(), compresslevel=9)
data = buf.getvalue()
open(os.path.join(out, name + '.zip'), 'wb').write(data)
open(os.path.join(out, name + '.zip.sha256.txt'), 'w', newline='\r\n').write(hashlib.sha256(data).hexdigest() + '  ' + name + '.zip\n')
PY

# 6. The scripts parse, and use nothing Windows PowerShell 5.1 lacks.
if command -v pwsh >/dev/null; then pwsh -NoProfile -File "$here/tests/Lint-Scripts.ps1" "$pack"; fi

echo
echo "Keel base $base_commit (tree $base_tree), patched tree $patched_tree ($patch_commits commits), SDK $sdk"
echo "MNO.Preparer.dll $(sha "$pack/payload/MNO-Loader/MNO.Preparer.dll")"
echo "Pack: $pack"
(cd "$pack" && find . -type f | sed 's|^\./||' | LC_ALL=C sort | while read -r f; do printf '  %10s  %s\n' "$(stat -c %s "$f")" "$f"; done)
echo "ZIP:  $out/$name.zip  $(cut -d' ' -f1 "$out/$name.zip.sha256.txt")"
