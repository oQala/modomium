#!/bin/bash
# Builds Modomium.sln (loader Modomium.dll, core Modomium.Core.dll, patcher Modomium.Updater.dll, tests) in the
# modomium-build container, after checking the translation tables (tools/lang.py check).
# Usage: tools/build.sh [Debug|Release]   (default: Release).
# Outputs: Modomium.Loader/bin/<config>/net48/Modomium.dll, Modomium/bin/<config>/net48/Modomium.Core.dll (+ .pdb) and
# Modomium.Updater/bin/<config>/net48/Modomium.Updater.dll
set -euo pipefail

PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
GAME="${VALHEIM_DIR:-$HOME/.local/share/Steam/steamapps/common/Valheim}"
MANAGED="$GAME/valheim_Data/Managed"
CONFIG="${1:-Release}"

[ -f "$MANAGED/assembly_valheim.dll" ] || { echo "Not found: $MANAGED/assembly_valheim.dll" >&2; exit 1; }

python3 -I "$PROJECT/tools/lang.py" check

# NuGet state in build/nuget (gitignored): a named volume would be owned by root, unreadable with keep-id.
mkdir -p "$PROJECT/build/nuget"
podman run --rm --userns=keep-id \
    -v "$PROJECT:/src" \
    -v "$MANAGED:/game/Managed:ro" \
    -v "$PROJECT/build/nuget:/nuget" \
    -w /src \
    modomium-build \
    dotnet build Modomium.sln -c "$CONFIG" -nologo

echo "Loader : $PROJECT/Modomium.Loader/bin/$CONFIG/net48/Modomium.dll"
echo "Core   : $PROJECT/Modomium/bin/$CONFIG/net48/Modomium.Core.dll"
echo "Patcher: $PROJECT/Modomium.Updater/bin/$CONFIG/net48/Modomium.Updater.dll"
