# Decisions — קפיצה גדולה 3D v0.1.0

- **Scenes built from code.** Every scene, prefab, material and animator comes from `Assets/Scripts/Editor/EditorTools*.cs` (`Setup`, `Content`). The level can be rebuilt deterministically from the CLI, and diffs stay reviewable.
- **Scale.** Kenney's platformer kit is 1 unit per block; in the world it's scaled ×3 (a block is 3 m) so the hero (1.5 m) gets Odyssey-like proportions. Each island has a single BoxCollider for clean ground and wall contacts.
- **Character controller.** A custom state machine on Unity's CharacterController (not physics-driven), so coyote time, jump buffer, step snapping and ledge grab are exact. All constants are in one ScriptableObject (`MoveTuning`).
- **Hero model.** No CC0 model of צוקי ציקי exists, so the hero is generated in Blender by script, in the 2D hero's palette, and skinned to Quaternius' Universal Animation Library skeleton (Humanoid avatar), which gives 80+ CC0 animations.
- **Toon look.** A custom URP shader: ramp lighting, rim, toon specular, an inverted-hull outline driven by smoothed normals baked into tangents, plus a dithered fade near the camera instead of transparency. Water and sky are custom shaders.
- **Camera.** Cinemachine 3 orbital follow with a Deoccluder against level geometry only (layer Default). Invisible arena walls are on a separate "Barrier" layer the camera ignores, so it never gets pushed into the hero. Zones can widen or lock the camera (open areas, boss).
- **Input.** New Input System actions built in code. Glyphs follow the last device used. DualSense light bar and haptics go through the Input System's DualSense support, on every platform. Touch controls appear on touch devices and hide while a gamepad is connected.
- **Quality.** Three presets (Low/Medium/High), auto-selected on first launch (GPU memory, CPU cores and platform). Low turns off post-processing, shortens decoration draw distance and, on Android, lowers the render scale. Mobile targets 30 fps; PC uses vsync.
- **Android.** IL2CPP, ARM64 only, min SDK 26, target 34, signed APK. The keystore is generated locally, backed up in `~/keystores`, and stored as GitHub secrets, never in the repo.
- **WebGL.** Gzip with decompression fallback (works on GitHub Pages without special headers), hosted in `docs/play`.
- **Update check.** At startup the game queries the GitHub Releases API (`releases/latest`) and offers a download link once per new version. There's no auto-install.
- **Testing.** `-autotest` runs scripted tours (movement, level, boss, hub) in a real build, logs measurements (jump heights, boss time, fps) and saves screenshots.
