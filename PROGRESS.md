# Progress — קפיצה גדולה 3D

## v0.1.0 (released 2026-12-05) — hub + test level. Stopped here, waiting for approval before more levels.
- Original 2D repo: only the tag v1-stable-backup was added (on f41dd46). Nothing else touched.
- Built: hub, Level 1 (meadow, cliffs, river with moving platforms, bank + checkpoint, secret island with a pound switch, wall-jump shaft, slopes, floating island, hex pillars, dragon arena), 5 big stars, slime + bat enemies, dragon mini-boss.
- Measured by autotest (RTX 2060 S, High, 1600×900): 60 fps; jumps 2.5 / 3.5 / 5.3 m, long jump 12.9 m, backflip 5.4 m; boss beaten in ~19 s.
- Platforms: Linux and Windows (zip), Android (signed APK, arm64), WebGL (docs/play).

## Known limits
- The APK hasn't been tested on a physical phone. The Windows build wasn't run (built on Linux).
- WebGL takes a few seconds on the first load (shader warm-up).

## Ideas for after approval
- More levels and worlds, Odyssey-style moon list, costume shop, cap/throw mechanic of our own.
