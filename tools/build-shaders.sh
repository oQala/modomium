#!/bin/bash
# Compiles the SmoothShading shader (tools/unity-shaders/) into a Unity bundle, copied to
# Modomium/Features/SmoothShading/smoothshading.bundle and then embedded in Modomium.Core.dll by tools/build.sh.
# Run it again only when the shader changes or when the game's Unity version changes (follow IMAGE below).
# Run in a terminal (needs network and podman); the Unity account credentials are asked on the keyboard:
#   tools/build-shaders.sh                   Log: /tmp/build-shaders.log (without the password)
#   tools/build-shaders.sh --release-seat    only gives back the Unity Personal seat (after a run that did not)
# NETWORK_WRAPPER: optional command run in front of podman, for a VPN split tunnel for instance (empty by default),
#   e.g. NETWORK_WRAPPER="my-vpn-exclude" tools/build-shaders.sh
exec > >(tee /tmp/build-shaders.log) 2>&1
set -uo pipefail

MODE=build
[ "${1:-}" = "--release-seat" ] && MODE=release
REPO="$(cd "$(dirname "$0")/.." && pwd)"
IMAGE=docker.io/unityci/editor:ubuntu-6000.0.75f1-windows-mono-3
SHADER="$REPO/tools/unity-shaders/Assets/Shaders/SmoothDeferredShading.shader"
BUNDLE="$REPO/Modomium/Features/SmoothShading/smoothshading.bundle"

step() { echo; echo "=== $* ==="; }
finish() {
    echo
    echo "Log: /tmp/build-shaders.log"
    echo "Press Enter to close."
    read -r
}
trap finish EXIT

if [ "${1:-}" = "--help" ]; then
    sed -n 2,9p "$0"
    exit 0
fi

step "Checks"
podman image exists "$IMAGE" || { echo "Image missing: run  podman pull $IMAGE  first"; exit 1; }
[ -f "$SHADER" ] || { echo "Shader missing: $SHADER"; exit 1; }
echo "Image: $IMAGE"
echo "Shader: $SHADER"

# Unity's servers may refuse connections coming from some VPNs: NETWORK_WRAPPER lets the container go around it,
# for this command only.
NET=()
if [ -n "${NETWORK_WRAPPER:-}" ]; then
    read -ra NET <<< "$NETWORK_WRAPPER"
    echo "Network: container started through: $NETWORK_WRAPPER"
fi

step "Unity account credentials (only used to activate, then give back, a Personal seat)"
read -rp "E-mail: " UNITY_EMAIL
read -rsp "Password (nothing is shown): " UNITY_PASSWORD
echo

if [ "$MODE" = release ]; then
    step "Unity container: giving back the seat"
else
    step "Unity container: activation, build, giving back the seat (several minutes)"
fi
before=$(stat -c %Y "$BUNDLE" 2>/dev/null || echo 0)
# Credentials through standard input (printf is a shell builtin: never on a command line); not through the
# environment, which a setuid wrapper does not pass on (activation received without credentials, 2026-09-27).
# Fixed host name: the licence client sees the same machine from one run to the next (assumed, not checked).
printf '%s\n%s\n' "$UNITY_EMAIL" "$UNITY_PASSWORD" | "${NET[@]}" podman run --rm -i --init \
    --hostname modomium-unity \
    -v "$REPO:/repo" \
    --entrypoint /bin/bash \
    "$IMAGE" /repo/tools/unity-shaders/build-in-container.sh "$MODE"
code=$?
unset UNITY_PASSWORD
[ "$MODE" = release ] && exit "$code"

step "Result"
after=$(stat -c %Y "$BUNDLE" 2>/dev/null || echo 0)
if [ "$code" -eq 0 ] && [ "$after" -gt "$before" ]; then
    echo "SUCCESS: $BUNDLE ($(stat -c %s "$BUNDLE") bytes)"
    echo "Next: tools/build.sh Release to embed it in Modomium.Core.dll."
else
    echo "FAILED (code $code): see the log above (lines \"FAILED\", \"error\", \"Shader error\")."
    exit 1
fi
