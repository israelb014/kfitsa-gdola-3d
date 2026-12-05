#!/bin/bash
# Builds every platform into Builds/ and packs release files into Builds/release/.
set -e
cd "$(dirname "$0")/.."
V=$(grep -oP 'Version = "\K[^"]+' Assets/Scripts/Editor/EditorTools.cs)
tools/unity.sh linux BuildLinux -buildTarget Linux64
tools/unity.sh windows BuildWindows -buildTarget Win64
tools/unity.sh webgl BuildWebGL -buildTarget WebGL
tools/build_android.sh
mkdir -p Builds/release; rm -f Builds/release/*
# ship only the player files (no IL2CPP/Burst debug folders, no autotest output), inside one named folder
X="--exclude=*_DoNotShip* --exclude=*_ButDontShipItWithYourGame* --exclude=_work"
rm -rf Builds/pack && mkdir -p Builds/pack
for P in Windows Linux; do rsync -a $X Builds/$P/ Builds/pack/kfitsa-gdola-3d-$P/; done
(cd Builds/pack && zip -qr ../release/kfitsa-gdola-3d-$V-windows.zip kfitsa-gdola-3d-Windows)
(cd Builds/pack && tar czf ../release/kfitsa-gdola-3d-$V-linux.tar.gz kfitsa-gdola-3d-Linux)
cp Builds/Android/kfitsa-gdola-3d-$V.apk Builds/release/kfitsa-gdola-3d-$V.apk
rm -rf docs/play; mkdir -p docs/play; cp -r Builds/WebGL/* docs/play/
ls -la Builds/release docs/play
