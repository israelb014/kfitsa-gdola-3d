# קפיצה גדולה 3D

A Hebrew 3D platformer starring צוקי ציקי, the hero of [קפיצה גדולה](https://github.com/israelb014/kfitsa-gdola).
**v0.1.0 is a test release: one hub plus one full level (about 5–8 minutes), with 5 big stars and a mini-boss.**

- Download page and in-browser play: https://israelb014.github.io/kfitsa-gdola-3d/
- Releases: https://github.com/israelb014/kfitsa-gdola-3d/releases

## Controls

| | DualSense / Xbox | Keyboard and mouse | Touch (Android) |
|---|---|---|---|
| Move | Left stick | WASD / arrows | Floating stick |
| Camera | Right stick | Mouse | Drag on the right half |
| Jump | ✕ / A | Space | Green button |
| Action (punch, dive in the air) | □ / X | E / left click | Blue button |
| Crouch / ground pound | R2 or L2 | Shift / C / right click | Orange button |
| Camera reset | L1 or R3 | Q / middle click | Camera button |
| Pause | Options / Menu | Esc / P | ⏸ |

Moves: triple jump (3 jumps in a row while running), long jump (crouch while running + jump), backflip (crouch in place + jump), side flip (reverse direction + jump), ground pound (crouch in the air), dive (action in the air), wall jump, ledge grab, slope slide, swimming.

## Building

Unity 6000.6.8f1. Everything runs from the command line:

```
tools/unity.sh setup Setup        # regenerate settings, materials, prefabs, scenes
tools/build_all.sh                # Linux, Windows, WebGL (-> docs/play), signed Android APK
tools/autotest.sh all             # automated play-through with screenshots in _work/shots
```

The Android keystore isn't in the repo. Locally it's read from `~/keystores/kfitsa-gdola-3d.env`; on GitHub it's stored as the secrets `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASS`.

Code layout: `Assets/Scripts/{Core,Player,Camera,Input,Gameplay,Enemies,UI,FX,Audio}`; editor builders that produce every scene and prefab from code are in `Assets/Scripts/Editor`. All movement constants live in `Assets/Resources/MoveTuning.asset`.

Credits: [CREDITS.md](CREDITS.md). Design decisions: [DECISIONS.md](DECISIONS.md).
