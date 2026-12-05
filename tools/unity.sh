#!/bin/bash
# Usage: tools/unity.sh <logname> [Method] [extra Unity args] ; one Unity batch run through the heavy-job lock.
cd "$(dirname "$0")/.."
U=$HOME/Unity/Hub/Editor/6000.6.8f1/Editor/Unity
log=Logs/$1.log
if [ -n "$2" ]; then m="-executeMethod Kfitsa3D.EditorTools.$2"; else m=""; fi
~/work/_tools/heavy.sh $U -batchmode -quit -projectPath . $m -logFile $log "${@:3}"
r=$?; echo "$1 exit=$r"; grep -E "error CS|Exception|STEP |BUILD |FAIL|WARN3D" $log | sort -u | head -40 | cut -c1-260; exit $r
