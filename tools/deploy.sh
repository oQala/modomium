#!/bin/bash
# Copies the loader Modomium.dll and the core Modomium.Core.dll (+ .pdb) into the game's BepInEx/plugins/Modomium/,
# the patcher Modomium.Updater.dll into BepInEx/patchers/ (used at the next launch), and the valheim_art/ artworks
# into the plugin's loading/ subfolder (LoadingArt).
# Safe while the game runs: each file is replaced by an atomic rename; the loader, mapped by Mono (which reads methods
# on demand), stays intact and the new one is used at the next launch; the core is read from its bytes.
# Usage: tools/deploy.sh [--build] [--dev] [--relaunch] [--target <folder>] [Debug|Release]   (default: Release)
#   --build    : build first (tools/build.sh), in a single command.
#   --dev      : hot reload: puts the plugins/Modomium/dev-reload marker; the loader then restarts the core as soon as
#                the date of Modomium.Core.dll changes (polled every second, F6 as a fallback), even in game. Without
#                --dev, the marker is removed (normal mode, keep it for the final test before a release).
#   --relaunch : after copying, waits for the game to close if it runs (polled every 5 s), then starts it again
#                through Steam with the -modomium-autojoin argument (automatic reconnection by the mod). Windows Steam
#                game under Proton or native Linux.
#   --target <folder> : another install of the game (same effect as VALHEIM_DIR), e.g. a Windows copy run under
#                Proton for VR: tools/deploy.sh --target ~/Games/Valheim-VR Release. Not with --relaunch (the relaunch
#                targets the game's Steam entry, appid 892970).
# Windows game (valheim.exe present): also puts the OpenXR loader of VrWindow (fetch-openxr-loader.sh, downloaded the
# first time). Not available: a message, and the rest of the deployment goes on.
set -euo pipefail

PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
GAME="${VALHEIM_DIR:-$HOME/.local/share/Steam/steamapps/common/Valheim}"
DEV=0
RELAUNCH=0
BUILD=0
TARGET=0
while [ $# -gt 0 ]; do
    case "$1" in
        --build) BUILD=1; shift ;;
        --dev) DEV=1; shift ;;
        --relaunch) RELAUNCH=1; shift ;;
        --target)
            [ $# -ge 2 ] || { echo "--target: game folder expected" >&2; exit 1; }
            GAME="${2%/}"; TARGET=1; shift 2 ;;
        *) break ;;
    esac
done
[ "$TARGET" = 0 ] || [ "$RELAUNCH" = 0 ] || { echo "--relaunch only applies to the Steam game, not with --target" >&2; exit 1; }
CONFIG="${1:-Release}"
LOADER="$PROJECT/Modomium.Loader/bin/$CONFIG/net48/Modomium.dll"
CORE="$PROJECT/Modomium/bin/$CONFIG/net48/Modomium.Core.dll"
PATCHER="$PROJECT/Modomium.Updater/bin/$CONFIG/net48/Modomium.Updater.dll"
PATCHERS="$GAME/BepInEx/patchers"
DEST="$GAME/BepInEx/plugins/Modomium"

[ "$BUILD" = 0 ] || "$PROJECT/tools/build.sh" "$CONFIG"
for f in "$LOADER" "$CORE" "${CORE%.dll}.pdb" "$PATCHER"; do
    [ -f "$f" ] || { echo "Missing, run tools/build.sh first: $f" >&2; exit 1; }
done
[ -d "$GAME/BepInEx" ] || { echo "BepInEx missing in $GAME, run tools/install-bepinex.sh first" >&2; exit 1; }
[ "$RELAUNCH" = 0 ] || command -v steam >/dev/null || { echo "steam not found in the PATH" >&2; exit 1; }

# Pending update (Updater, modomium_updatetest): the patcher would install it at launch over this deployment, loader
# included.
if [ -d "$DEST/update" ]; then
    gio trash "$DEST/update"
    echo "Pending update moved to the trash: $DEST/update"
fi

# Copy through an atomic rename: never a half-written file, neither for Mono nor for the loader's polling.
# The .pdb before the core: the loader reads both again as soon as the core's date changes.
install_atomic() {
    cp "$1" "$2.new"
    mv -f "$2.new" "$2"
}
mkdir -p "$DEST"
install_atomic "$LOADER" "$DEST/Modomium.dll"
install_atomic "${CORE%.dll}.pdb" "$DEST/Modomium.Core.pdb"
install_atomic "$CORE" "$DEST/Modomium.Core.dll"
echo "Deployed: $DEST/Modomium.dll (loader, active at the next launch) and Modomium.Core.dll"
if [ "$DEV" = 1 ]; then
    touch "$DEST/dev-reload"
    echo "Dev mode: hot reload on (marker $DEST/dev-reload)"
elif [ -f "$DEST/dev-reload" ]; then
    rm -f "$DEST/dev-reload"
    echo "Normal mode: dev-reload marker removed"
fi
mkdir -p "$PATCHERS"
cp "$PATCHER" "$PATCHERS/Modomium.Updater.dll.new"
mv -f "$PATCHERS/Modomium.Updater.dll.new" "$PATCHERS/Modomium.Updater.dll"
echo "Patcher: $PATCHERS/Modomium.Updater.dll (active at the next launch)"
if [ -d "$PROJECT/valheim_art" ]; then
    rsync -a "$PROJECT/valheim_art/" "$DEST/loading/"
    echo "Artworks: $(find "$DEST/loading" -maxdepth 1 -type f | wc -l) file(s) in $DEST/loading/"
fi

# Windows game (Steam under Proton, VR copy): Khronos OpenXR loader for VrWindow (Backend = OpenXR)
if [ -f "$GAME/valheim.exe" ]; then
    if "$PROJECT/tools/fetch-openxr-loader.sh"; then
        install_atomic "$PROJECT/build/openxr/openxr_loader.dll" "$DEST/openxr_loader.dll"
        echo "OpenXR loader: $DEST/openxr_loader.dll"
    else
        echo "OpenXR loader not copied: VrWindow will not start with OpenXR" >&2
    fi
fi

[ "$RELAUNCH" = 1 ] || exit 0
# Steam game running, native or under Proton: Steam's launcher ("reaper SteamLaunch AppId=892970", alive until the
# game ends) or the executable under its Linux or Windows path (Z:\…\common\Valheim\valheim.exe as ps shows it under
# Wine).
game_running() {
    pgrep -f 'AppId=892970( |$)' >/dev/null \
        || pgrep -if 'common[/\\]Valheim[/\\]valheim\.(exe|x86_64)( |$)' >/dev/null
}
if game_running; then
    echo "Valheim is running: waiting for the game to close…"
    while game_running; do sleep 5; done
    sleep 3  # lets Steam notice the game ended, otherwise -applaunch may be ignored
fi
echo "Starting Valheim again through Steam (-modomium-autojoin)…"
setsid nohup steam -applaunch 892970 -modomium-autojoin >/dev/null 2>&1 &
