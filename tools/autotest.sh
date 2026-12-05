#!/bin/bash
# Usage: tools/autotest.sh [tour] [extra args] ; runs the Linux build with scripted input, screenshots to _work/shots
cd "$(dirname "$0")/.."
mkdir -p _work/shots
L="$HOME/.config/unity3d/Kfitsa/קפיצה גדולה 3D/Player.log"
DISPLAY=${DISPLAY:-:0} timeout 400 Builds/Linux/KfitsaGdola3D.x86_64 -autotest -tour "${1:-all}" -shots "$PWD/_work/shots" -screen-fullscreen 0 -screen-width 1600 -screen-height 900 "${@:2}"
echo "exit=$?"
grep -aE "AUTO|Exception|Loaded |NullRef" "$L" | head -60
