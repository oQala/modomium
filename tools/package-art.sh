#!/bin/bash
# Archive of the loading screen artworks: valheim_art/ → build/dist/Modomium-loading.zip, holding a loading/ folder
# (to extract into BepInEx/plugins/Modomium/). Images recompressed to jpg quality 94, resolution limited to MAX_SIZE
# (width or height), without metadata. The artworks belong to Iron Gate; the archive is published separately from
# the mod.
# Fixed UTC dates on every entry (reproducible archive): SOURCE_DATE_EPOCH, default 315532800 (1980-01-01 00:00:00
# UTC, the oldest zip date).
# Usage: tools/package-art.sh [max size in px, default 3840]
set -euo pipefail
export TZ=UTC   # zip stores local times: UTC gives no time zone away

PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
SRC="$PROJECT/valheim_art"
ZIP="$PROJECT/build/dist/Modomium-loading.zip"
MAX_SIZE="${1:-3840}"
QUALITY=94   # JPEG quality: no visible loss on these artworks
: "${SOURCE_DATE_EPOCH:=315532800}"

command -v convert >/dev/null || { echo "ImageMagick (convert) required." >&2; exit 1; }
[ -d "$SRC" ] || { echo "Artworks folder not found: $SRC" >&2; exit 1; }
[[ $SOURCE_DATE_EPOCH =~ ^[0-9]+$ ]] || { echo "SOURCE_DATE_EPOCH is not a unix time: $SOURCE_DATE_EPOCH" >&2; exit 1; }

STAGE="$(mktemp -d)"
trap 'rm -rf "$STAGE"' EXIT
mkdir -p "$STAGE/loading" "$(dirname "$ZIP")"

for f in "$SRC"/*; do
    case "${f,,}" in *.jpg|*.jpeg|*.png) ;; *) continue ;; esac
    name="$(basename "${f%.*}").jpg"
    convert "$f" -auto-orient -strip -resize "${MAX_SIZE}x${MAX_SIZE}>" -quality "$QUALITY" "$STAGE/loading/$name"
    printf '%-28s %s → %s\n' "$name" "$(du -h "$f" | cut -f1)" "$(du -h "$STAGE/loading/$name" | cut -f1)"
done

find "$STAGE/loading" -exec touch -h -d "@$SOURCE_DATE_EPOCH" {} +
rm -f "$ZIP"
(cd "$STAGE" && zip -q -r -X "$ZIP" loading)
echo "Archive: $ZIP ($(du -h "$ZIP" | cut -f1), images: $(find "$STAGE/loading" -type f | wc -l))"
