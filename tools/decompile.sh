#!/bin/bash
# Decompiles assembly_valheim.dll into a C# project with ilspycmd in the modomium-build container.
# Usage: tools/decompile.sh [output folder] [assembly]   (defaults: $TMPDIR/valheim-decompiled, assembly_valheim;
#        other useful DLLs: assembly_utils, gui_framework, assembly_guiutils)
set -euo pipefail

PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
GAME="${VALHEIM_DIR:-$HOME/.local/share/Steam/steamapps/common/Valheim}"
MANAGED="$GAME/valheim_Data/Managed"
# Absolute path required: podman takes a relative path for a volume name
OUT="$(realpath -m "${1:-${TMPDIR:-/tmp}/valheim-decompiled}")"

[ -f "$MANAGED/assembly_valheim.dll" ] || { echo "Not found: $MANAGED/assembly_valheim.dll" >&2; exit 1; }
mkdir -p "$OUT"

podman run --rm --userns=keep-id \
    -v "$PROJECT:/src" \
    -v "$MANAGED:/game/Managed:ro" \
    -v "$OUT:/out" \
    modomium-build \
    ilspycmd -p -o /out -r /game/Managed "/game/Managed/${2:-assembly_valheim}.dll"

echo "Decompiled into: $OUT"
