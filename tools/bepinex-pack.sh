# BepInExPack_Valheim, the BepInEx build the mod is made for, for install-bepinex.sh and package.sh (sourced): its
# version and the SHA-256 of its Thunderstore archive, kept in build/cache/ once downloaded.
# Source: https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/
BEPINEX_VERSION=5.4.2350
BEPINEX_SHA256=37a91c000b4e88f2ed7a4bd7d812239852d2e36cbf0ff0a9f5faacfba46b105f

# Prints the path of the archive in <project>/build/cache/, downloaded first if missing. Status 1 if the download fails
# or the file (cached or downloaded) does not have BEPINEX_SHA256: a wrong cached file is refused, never replaced.
bepinex_pack() {
    local cache="$1/build/cache/BepInExPack_Valheim-$BEPINEX_VERSION.zip"
    local url="https://thunderstore.io/package/download/denikson/BepInExPack_Valheim/$BEPINEX_VERSION/"
    if [ ! -f "$cache" ]; then
        mkdir -p "${cache%/*}" || return 1
        echo "Downloading BepInExPack_Valheim $BEPINEX_VERSION: $url" >&2
        # Through a temporary file, so that a truncated or wrong download is never kept in the cache
        curl -fL --retry 3 -o "$cache.part" "$url" || { rm -f "$cache.part"; return 1; }
        bepinex_sha_ok "$cache.part" || { rm -f "$cache.part"; echo "Unexpected SHA-256: $url" >&2; return 1; }
        mv "$cache.part" "$cache" || return 1
    fi
    bepinex_sha_ok "$cache" || { echo "Unexpected SHA-256, delete the file to download it again: $cache" >&2; return 1; }
    echo "$cache"
}

bepinex_sha_ok() { [ "$(sha256sum "$1" | cut -d' ' -f1)" = "$BEPINEX_SHA256" ]; }
