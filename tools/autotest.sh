#!/bin/bash
# Usage: tools/autotest.sh [extra args, e.g. -levels 1,2 -quality 0] ; plays every world-1 level with the route bot,
# screenshots and report.txt to _work/shots
cd "$(dirname "$0")/.."
mkdir -p _work/shots
L="$HOME/.config/unity3d/Kfitsa/קפיצה גדולה 3D/Player.log"
DISPLAY=${DISPLAY:-:0} timeout 2400 Builds/Linux/KfitsaGdola3D.x86_64 -autotest -shots "$PWD/_work/shots" -screen-fullscreen 0 -screen-width 1600 -screen-height 900 "$@"
echo "exit=$?"
grep -aE "AUTO|INPUT|Exception|Loaded |NullRef|LEVEL " "$L" | head -120 | cut -c1-300
