#!/bin/bash
# Official Khronos OpenXR loader for Windows x64, used by the VR window: build/openxr/openxr_loader.dll, extracted from
# the release zip of OpenXR-SDK-Source (kept in build/cache/, downloaded if missing), both checked against their SHA-256.
# Nothing to do if the right file is already there.
# Usage: tools/fetch-openxr-loader.sh   (called by deploy.sh and package.sh)
set -euo pipefail

VERSION=1.1.63
ZIP_SHA=01c631aeabbfe0879540f77ef833416c532a20746285b494630160c23588b771
DLL_SHA=66946ea6e9cc2649e299ec412521c5eafe56c635d05055097fe4db81e11932df
PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
NAME="openxr_loader_windows-$VERSION.zip"
CACHE="$PROJECT/build/cache/$NAME"
DLL="$PROJECT/build/openxr/openxr_loader.dll"

sha_ok() { [ -f "$1" ] && [ "$(sha256sum "$1" | cut -d' ' -f1)" = "$2" ]; }

if sha_ok "$DLL" "$DLL_SHA"; then exit 0; fi
mkdir -p "$(dirname "$CACHE")" "$(dirname "$DLL")"
if ! sha_ok "$CACHE" "$ZIP_SHA"; then
    echo "Downloading the Khronos OpenXR loader $VERSION…"
    curl -fL --retry 3 -o "$CACHE.part" \
        "https://github.com/KhronosGroup/OpenXR-SDK-Source/releases/download/release-$VERSION/$NAME"
    sha_ok "$CACHE.part" "$ZIP_SHA" || { echo "Unexpected SHA-256: $CACHE.part" >&2; exit 1; }
    mv "$CACHE.part" "$CACHE"
fi
unzip -p "$CACHE" x64/bin/openxr_loader.dll > "$DLL.new"
sha_ok "$DLL.new" "$DLL_SHA" || { echo "Unexpected SHA-256: $DLL.new" >&2; exit 1; }
mv -f "$DLL.new" "$DLL"
echo "OpenXR loader: $DLL"
