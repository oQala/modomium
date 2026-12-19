#!/bin/bash
# Run INSIDE the unityci/editor container by tools/build-shaders.sh (repository mounted on /repo), with a Unity
# account (e-mail then password, one line each on standard input):
#   build (default): activates a Unity Personal seat, builds the bundle, then gives the seat back in every case;
#   release        : only gives the seat back (recovery after a run that did not).
# A Personal seat stays taken until it is given back. Licence client: Unity.Licensing.Client 1.17 (--help);
# --return-ulf of game-ci/cli (PR #246) only returns .ulf licences, not the seat taken by --activate-all.
# Editor: unity-editor wrapper of the image (game-ci/docker, images/ubuntu/editor/Dockerfile).
set -uo pipefail

MODE="${1:-build}"
ULC=/opt/unity/Editor/Data/Resources/Licensing/Client/Unity.Licensing.Client
PROJECT=/repo/tools/unity-shaders

step() { echo; echo "=== $* ==="; }
ulc() { "$ULC" "$@" --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD"; }

release_seat() {
    step "Giving back the Unity Personal seat"
    if ulc --deactivate-all; then
        echo "Seat given back."
    else
        echo "FAILED to give the seat back: it may still be taken (see \"Seats\" below)."
    fi
    step "Account seats after giving back"
    ulc --show-seats
}

step "Credentials (read on standard input)"
read -r UNITY_EMAIL
read -r UNITY_PASSWORD
[ -n "$UNITY_EMAIL" ] && [ -n "$UNITY_PASSWORD" ] || { echo "FAILED: empty e-mail or password"; exit 11; }
echo "Received."

step "Account seats before the operation"
ulc --show-seats

if [ "$MODE" = release ]; then
    release_seat
    exit 0
fi

# Armed before the activation: an interrupted or badly recorded activation leaves no seat taken.
trap release_seat EXIT
trap 'exit 130' INT TERM HUP

step "Activating the Unity Personal licence"
ulc --activate-all --include-personal
code=$?
if [ "$code" -ne 0 ]; then
    echo "Activation FAILED (code $code). Known causes: credentials, network (some VPNs are refused, see"
    echo "NETWORK_WRAPPER in tools/build-shaders.sh), no free seat left (previous run did not give it back:"
    echo "tools/build-shaders.sh --release-seat), two-factor authentication enabled."
    exit 10
fi

step "Building the shader and the bundle (Unity editor, Windows 64-bit target)"
unity-editor -nographics -quit -buildTarget Win64 -projectPath "$PROJECT" \
    -executeMethod BuildShaderBundle.Build -logFile -
code=$?
if [ "$code" -eq 0 ]; then echo "Unity editor: OK"; else echo "Unity editor: FAILED (code $code)"; fi
exit "$code"
