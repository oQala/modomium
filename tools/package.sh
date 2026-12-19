#!/bin/bash
# Builds the Windows archive given to players: build/dist/Modomium-<version>-windows.zip
# Content (to extract as is into the Valheim folder): BepInExPack_Valheim for Windows (winhttp.dll,
# doorstop_config.ini, BepInEx/) + BepInEx/plugins/Modomium/{Modomium.dll (loader), Modomium.Core.dll + .pdb (line
# numbers in the players' logs), openxr_loader.dll (fetch-openxr-loader.sh), version.txt, LICENSE,
# THIRD-PARTY-NOTICES.md, LICENSES/} + BepInEx/patchers/Modomium.Updater.dll (installs the update downloaded by the
# Updater feature at the next launch).
# No artworks.
# The pack is downloaded from Thunderstore and kept in build/cache/, checked against its SHA-256 (bepinex-pack.sh).
# Fixed UTC dates on every entry (reproducible archive): SOURCE_DATE_EPOCH, by default the time of the last commit.
# Usage: tools/package.sh   (after tools/build.sh; downloads the pack the first time)
set -euo pipefail
export TZ=UTC   # zip stores local times: UTC gives no time zone away

PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
LOADER="$PROJECT/Modomium.Loader/bin/Release/net48/Modomium.dll"
CORE="$PROJECT/Modomium/bin/Release/net48/Modomium.Core.dll"
PATCHER="$PROJECT/Modomium.Updater/bin/Release/net48/Modomium.Updater.dll"
LICENCE_FILES=(LICENSE THIRD-PARTY-NOTICES.md LICENSES/LGPL-2.1.txt LICENSES/Apache-2.0.txt)
VERSION="$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' "$PROJECT/Modomium/Modomium.csproj")"
. "$PROJECT/tools/bepinex-pack.sh"
DIST="$PROJECT/build/dist"
ZIP="$DIST/Modomium-$VERSION-windows.zip"
: "${SOURCE_DATE_EPOCH:=$(git -C "$PROJECT" log -1 --format=%ct)}"

[ -n "$VERSION" ] || { echo "Version not found in Modomium/Modomium.csproj" >&2; exit 1; }
[[ $SOURCE_DATE_EPOCH =~ ^[0-9]+$ ]] || { echo "SOURCE_DATE_EPOCH is not a unix time: $SOURCE_DATE_EPOCH" >&2; exit 1; }
for f in "$LOADER" "$CORE" "${CORE%.dll}.pdb"; do
    [ -f "$f" ] || { echo "DLL missing, run tools/build.sh first: $f" >&2; exit 1; }
done
[ -f "$PATCHER" ] || { echo "Patcher missing, run tools/build.sh first: $PATCHER" >&2; exit 1; }
for f in "${LICENCE_FILES[@]}"; do
    [ -f "$PROJECT/$f" ] || { echo "Licence file missing: $PROJECT/$f" >&2; exit 1; }
done

# 1. BepInEx pack (cache, downloaded if missing, SHA-256 checked).
CACHE="$(bepinex_pack "$PROJECT")"
# Expected layout (Thunderstore): manifest.json, icon.png, README.md, CHANGELOG.md at the root,
# and BepInExPack_Valheim/{winhttp.dll, doorstop_config.ini, BepInEx/, doorstop_libs/, *.sh, changelog.txt}.
for f in BepInExPack_Valheim/winhttp.dll BepInExPack_Valheim/doorstop_config.ini BepInExPack_Valheim/BepInEx/core/BepInEx.dll; do
    unzip -l "$CACHE" "$f" >/dev/null 2>&1 || { echo "Unexpected zip (no $f): $CACHE" >&2; exit 1; }
done

# 2. Archive tree: game root = content of BepInExPack_Valheim/ without the Linux/macOS files nor the Thunderstore
#    metadata, then the plugin.
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
unzip -q "$CACHE" -d "$WORK/unz"
rsync -a "$WORK/unz/BepInExPack_Valheim/" "$WORK/root/" \
    --exclude manifest.json --exclude icon.png --exclude README.md --exclude CHANGELOG.md --exclude changelog.txt \
    --exclude 'start_game_bepinex.sh' --exclude 'start_server_bepinex.sh' --exclude 'run_bepinex.sh' \
    --exclude 'doorstop_libs/' --exclude 'libdoorstop*' --exclude '.DS_Store'
if find "$WORK/root" \( -name '*.sh' -o -name '*.so' -o -name '*.dylib' \) | grep -q .; then
    echo "Non-Windows files left in the archive:" >&2
    find "$WORK/root" \( -name '*.sh' -o -name '*.so' -o -name '*.dylib' \) >&2
    exit 1
fi
PLUGIN="$WORK/root/BepInEx/plugins/Modomium"
mkdir -p "$PLUGIN"
"$PROJECT/tools/fetch-openxr-loader.sh"
cp "$LOADER" "$CORE" "${CORE%.dll}.pdb" "$PROJECT/build/openxr/openxr_loader.dll" "$PLUGIN/"
printf '%s\n' "$VERSION" > "$PLUGIN/version.txt"   # read by installer/Installer-Modomium.bat ("already up to date")
for f in "${LICENCE_FILES[@]}"; do
    mkdir -p "$(dirname "$PLUGIN/$f")"
    cp "$PROJECT/$f" "$PLUGIN/$f"
done
mkdir -p "$WORK/root/BepInEx/patchers"
cp "$PATCHER" "$WORK/root/BepInEx/patchers/"

# 3. Zip: one fixed date on every entry and folder; -X: no owner nor extra timestamp fields.
find "$WORK/root" -exec touch -h -d "@$SOURCE_DATE_EPOCH" {} +
mkdir -p "$DIST"
rm -f "$ZIP"
(cd "$WORK/root" && zip -q -r -X "$ZIP" .)

echo "Archive: $ZIP ($(du -h "$ZIP" | cut -f1), entries dated $(date -u -d "@$SOURCE_DATE_EPOCH" '+%F %T') UTC)"
echo "Root   : $(ls "$WORK/root" | tr '\n' ' ')"
echo "Plugin : $(ls "$PLUGIN" | tr '\n' ' ')"
echo "Patcher: $(ls "$WORK/root/BepInEx/patchers" | tr '\n' ' ')"
