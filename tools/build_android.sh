#!/bin/bash
# Signed APK. The keystore and its passwords live only outside the repo (~/keystores/kfitsa-gdola-3d.env);
# in CI they come from the GitHub secrets ANDROID_KEYSTORE_BASE64 / ANDROID_KEYSTORE_PASS / ANDROID_KEY_ALIAS / ANDROID_KEY_PASS.
cd "$(dirname "$0")/.."
ENV=${KFITSA3D_ENV:-$HOME/keystores/kfitsa-gdola-3d.env}
[ -f "$ENV" ] || { echo "missing $ENV"; exit 1; }
set -a; . "$ENV"; set +a
tools/unity.sh android BuildAndroid -buildTarget Android
