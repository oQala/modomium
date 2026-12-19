#!/bin/bash
# Installs BepInExPack_Valheim into the game folder (run in a terminal). The pack serves both versions of the game:
# Windows under Proton (winhttp.dll + doorstop_config.ini) and native Linux (start_game_bepinex.sh + doorstop_libs/).
# Version, source and SHA-256 of the pack: bepinex-pack.sh (archive kept in build/cache/).
exec > >(tee /tmp/install-bepinex.log) 2>&1
set -e

PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
. "$PROJECT/tools/bepinex-pack.sh"
GAME="${VALHEIM_DIR:-$HOME/.local/share/Steam/steamapps/common/Valheim}"
WORK="$(mktemp -d /tmp/bepinex-XXXX)"
trap 'rm -rf "$WORK"' EXIT

if [ -f "$GAME/valheim.exe" ]; then
    LAUNCH_OPTION='WINEDLLOVERRIDES="winhttp=n,b" %command%'   # without it, Wine loads its own winhttp and ignores Doorstop
elif [ -x "$GAME/valheim.x86_64" ]; then
    LAUNCH_OPTION='./start_game_bepinex.sh %command%'
else
    echo "Game not found in $GAME (neither valheim.exe nor valheim.x86_64)"
    exit 1
fi

echo "=== Step 1: download BepInExPack_Valheim $BEPINEX_VERSION (unless already in build/cache/), check its SHA-256 ==="
echo "Press Enter to run it, or Ctrl+C to cancel..."
read
PACK="$(bepinex_pack "$PROJECT")"
unzip -q "$PACK" -d "$WORK/unz"
ls "$WORK/unz/BepInExPack_Valheim"

echo
echo "=== Step 2: copy the content of BepInExPack_Valheim/ into $GAME ==="
echo "(BepInEx/, winhttp.dll, doorstop_config.ini, doorstop_libs/, start_game_bepinex.sh, etc.; no game file is replaced)"
echo "Press Enter to run it..."
read
cp -r "$WORK/unz/BepInExPack_Valheim/." "$GAME/"
chmod u+x "$GAME/start_game_bepinex.sh"
ls "$GAME"

echo
echo "=== Done. Last step, by hand in Steam ==="
echo "Library > Valheim > Properties > Launch options:"
echo "    $LAUNCH_OPTION"
echo "At the next launch, BepInEx will write $GAME/BepInEx/LogOutput.log"
echo "Press Enter to close."
read
