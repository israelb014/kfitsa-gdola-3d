# Progress — קפיצה גדולה 3D

## v0.2.0 (2026-12-05) — change of direction: 2.5D side-scroller, world 1. Stopped here, waiting for approval before world 2.
- Backup of the open-world version: tag `v0.1.0-open-world-backup`; the v0.1.0 release stays up. The original 2D repo wasn't touched.
- Built: title screen (painted background, 3D logo, hopping hero), world map (painted island, walking hero, stars over cleared stops), levels 1-1, 1-2, 1-3 rebuilt from the 2D layouts in 2.5D, each with 3 special coins, a secret room and a hidden magic flower (26 s magic moment: magic sky, purple-turquoise grading, floating blocks, glowing path, new music, big star).
- New hero model with 12 animations and an expressive face; five round enemies; Wonder-style movement (skid, run, variable jump, coyote time, jump buffer, apex float, corner correction, wall jump, ground pound, crouch, stomp bounce).
- Autotest (RTX 2060 S, High, 1600×900): the route bot finishes all three levels in the real build with 3/3 special coins, the secret room, the magic flower and the magic star, no deaths; 60 fps average.
- Platforms: Linux and Windows (zip), Android (signed APK, arm64, same keystore as v0.1.0), WebGL (docs/play).

## Known limits
- The APK hasn't been tested on a physical phone. The Windows build wasn't run (built on Linux).
- In-game route planning for level 1-3 takes about 1.5 minutes during the autotest (offline: `tools/simtest`, 25 s).
- The logo has a tiny notch artefact on the ג.

## Ideas for after approval
- World 2 (the fourth stop on the map is already there, marked "בקרוב"), more magic-flower effects per level, a boss level.

---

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
