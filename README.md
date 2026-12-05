# קפיצה גדולה 3D

A Hebrew 2.5D side-scrolling platformer starring צוקי ציקי, the hero of [קפיצה גדולה](https://github.com/israelb014/kfitsa-gdola):
2D platforming left and right, with a real-3D hero, enemies and play line in front of painted parallax backdrops.
**v0.2.0: world 1 (three levels from the 2D game, rebuilt in 2.5D), each with 3 special coins, a secret room and a hidden magic flower.**

- Download page and in-browser play: https://israelb014.github.io/kfitsa-gdola-3d/
- Releases: https://github.com/israelb014/kfitsa-gdola-3d/releases
- The earlier open-world version stays available as the tag `v0.1.0-open-world-backup` and the v0.1.0 release.

## Controls

| | DualSense / Xbox | Keyboard and mouse | Touch (Android) |
|---|---|---|---|
| Move | Left stick | A/D or ←/→ | Floating stick (past 80% runs) |
| Jump (hold for higher) | ✕ ○ / A B | Space / Z | Green button |
| Run (hold) | □ △ / X Y | Shift / X / E / left click | Blue button |
| Crouch / ground pound in the air | R2 or L2, or stick down | S / ↓ / C / right click | Orange button, or stick down |
| Enter a door | Stick up | W / ↑ | Stick up |
| Pause | Options / Menu | Esc / P | ⏸ |

Moves: variable-height jump, running jump, wall slide and wall jump, ground pound (breaks bricks when big), crouch, higher
bounce off enemies while holding jump, springs (hold jump for full height). The grow block makes צוקי ציקי big: he jumps higher and breaks bricks.

**The magic flower:** every level hides one. Touching it transforms the level for 26 seconds: the sky turns magic, the colours go
purple-turquoise, blocks float and sway, a glowing path appears in the air, the music changes, and a big star waits at the end of the path.

## Building

Unity 6000.6.8f1. Everything runs from the command line:

```
tools/unity.sh setup Setup        # regenerate settings, materials, prefabs, scenes
tools/build_all.sh                # Linux, Windows, WebGL (-> docs/play), signed Android APK
tools/autotest.sh                 # the bot plays every world-1 level (and the magic flower); screenshots in _work/shots
dotnet run -c Release --project tools/simtest   # plan all levels offline with the same bot (no Unity)
```

The Android keystore isn't in the repo. Locally it's read from `~/keystores/kfitsa-gdola-3d.env`; on GitHub it's stored as the secrets `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASS`.

Code layout: `Assets/Scripts/{Core,Player,Camera,Input,Gameplay,Enemies,UI,FX,Audio}`; editor builders that produce every scene and prefab from code are in `Assets/Scripts/Editor`. All movement constants live in `Assets/Resources/MoveTuning.asset`.

Credits: [CREDITS.md](CREDITS.md). Design decisions: [DECISIONS.md](DECISIONS.md).
