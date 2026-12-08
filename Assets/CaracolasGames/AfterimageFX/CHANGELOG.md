# Changelog

All notable changes to Afterimage FX are documented here.

## [1.0.0] – Unreleased

First release.

### Capture
- Skinned pose capture with `SkinnedMeshRenderer.BakeMesh` into meshes owned by the ghost. The source mesh is never modified.
- Static part capture (`MeshFilter` + `MeshRenderer`). Only the Transform is recorded; the source mesh is referenced, never copied.
- Multi-part characters: target, additional and static renderers are captured into one logical ghost with a shared fade, offset and scale. Disabled or inactive parts are skipped. An ignore list excludes parts.
- Optional baking of the Transform scale into the vertices, for scaled rigs.

### Controller and pooling
- `AfterimageController` with `Spawn`, `Play`, `Stop` (two stop modes), `ClearGhosts`, `SetProfile`, `SetIntensity` and renderer management API.
- At most one ghost per character per frame.
- Per-character pool with a hard limit (1–128), prewarm, and two saturation policies (`RecycleOldest`, `DiscardNew`).
- Diagnostics: `LastSpawnResult`, `LastCaptureStatus`, `LastCapturedPieceCount`, pool statistics.
- Explicit resource ownership: ghost meshes are released when a ghost, controller or character is destroyed, or when the scene unloads.

### Profiles
- `AfterimageProfile` ScriptableObject with timing, look, fade curve, placement, limits and unscaled-time option. Invalid values are sanitised, and problems are reported in the Inspector.
- Four presets: ClassicFighter, CyberHologram, ShadowNinja, SpeedDash.

### Triggers
- `SpeedAfterimageTrigger`: speed measured from a Transform or reported from code (`SetSpeed`, `SetVelocity`), with hysteresis, minimum active time, smoothing, a teleport filter and an `ActiveChanged` event.
- `AfterimageDashTrigger`: timed or open-ended dashes, an optional dash-only profile that is restored safely afterwards, a maximum duration and a `DashChanged` event.
- `AfterimageAnimationEventBridge`: Animation Event functions for spawn, play/stop, dash, intensity and profile changes. Spawns are deferred to `LateUpdate`.

### Rendering
- URP shader `Caracolas Games/Afterimage FX/Ghost Unlit`: alpha or additive blending, HDR glow, optional Fresnel rim, configurable ZTest and Cull, and an optional depth prepass.
- Fading through `MaterialPropertyBlock` (`_GhostColor`), with no material instancing.

### Editor
- Custom Inspector with grouped sections, child-renderer discovery with confirmation, trigger shortcuts and Play Mode debug buttons.
- Non-destructive Setup Wizard, applied as a single Undo step.
- Shader GUI with blend mode and depth prepass helpers.

### Samples and tests
- Demo scene with a code-generated placeholder mannequin, on-screen controls and a preset comparison row.
- Example scripts for keyboard control and external speed input, plus a debug overlay.
- EditMode, Editor and PlayMode test suites.

### Performance and safety
- Steady-state `Spawn()` and the control calls allocate no managed memory (verified by tests).
- Prewarm runs in `Start`, so controllers added from code prewarm with their assigned profile.
- `AfterimageQuality`: project-wide `MaxCapturesPerFrame` budget, with the new `AfterimageSpawnResult.FrameBudgetExceeded` result, and `SpawnIntervalMultiplier`.
- Profiler markers `AfterimageFX.Capture` and `AfterimageFX.Tick`.
