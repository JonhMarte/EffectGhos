# Afterimage FX – Character Ghost Trail System

**Caracolas Games** · Unity 6 · Universal Render Pipeline (URP)

Afterimage FX freezes the current pose of a 3D character and leaves fading ghost silhouettes behind it. You can trigger it by hand, by movement speed, by a dash, or from Animation Events. It is built as a Unity Asset Store tool. The core has no coupling to Rigidbody, CharacterController, NavMeshAgent or Animator, so it works with any movement or animation system.

> **Status: pre-1.0, in development.** Every automated test passes (EditMode 173/173, PlayMode 87/87 on Unity 6000.2.12f1 + URP 17.2.0, Windows 11, batch mode without GPU). Visual checks, player builds, mobile devices and performance measurements are **still pending**. See [Known limitations](#known-limitations) and the [QA matrix](DevNotes/Phase15_QA_Matrix.md).

---

## Contents

- [Features](#features)
- [Requirements](#requirements)
- [Getting started](#getting-started)
- [Quick start (5 minutes)](#quick-start-5-minutes)
- [How it works](#how-it-works)
- [Components](#components)
- [Profiles and presets](#profiles-and-presets)
- [Ghost shader](#ghost-shader)
- [Scripting API](#scripting-api)
- [Demo scene](#demo-scene)
- [Performance notes](#performance-notes)
- [Troubleshooting](#troubleshooting)
- [Repository layout](#repository-layout)
- [Running the tests](#running-the-tests)
- [Known limitations](#known-limitations)
- [Documentation](#documentation)

---

## Features

- **Pose capture.**
  - Skinned meshes are baked with `SkinnedMeshRenderer.BakeMesh` into meshes owned by the ghost, so the ghost keeps its pose while the character keeps animating.
  - Rigid parts (`MeshFilter` + `MeshRenderer`) only record their Transform. Their mesh is referenced, never copied or modified.
- **Multi-part characters.**
  - Body, clothes, hair, armour, weapons and props are captured into **one logical ghost** that shares the fade, offset and scale.
  - Disabled or inactive parts are skipped.
  - An ignore list excludes parts such as auras or VFX.
- **Triggers.**
  - Manual: `Spawn`, `Play` and `Stop`.
  - Speed: measured from a Transform or fed from your own code, with hysteresis, smoothing and teleport rejection.
  - Dash: timed or open-ended, with an optional profile that is used only during the dash and restored safely afterwards.
  - Animation Events bridge.
- **Profiles.** Reusable `ScriptableObject` assets for timing, look, placement and limits. You can swap them at runtime without recompiling. Four presets are included.
- **Pooling with hard limits.**
  - Each character has a maximum number of ghosts alive.
  - When the pool is full, you choose between two policies: `RecycleOldest` or `DiscardNew`.
  - Optional prewarm creates the ghosts up front.
  - At most one ghost is created per character per frame.
- **Fade without material instancing.** Opacity is written to `_GhostColor` through a `MaterialPropertyBlock`.
- **URP ghost shader.**
  - Unlit and transparent.
  - Alpha or additive blending, HDR glow and an optional Fresnel rim.
  - Optional depth prepass that hides inner faces of solid silhouettes.
- **Explicit resource ownership.** Ghost meshes are released when ghosts, controllers or characters are destroyed, or when the scene unloads. Tests cover all of these cases.
- **Editor tooling.**
  - Grouped custom Inspector with child-renderer discovery and Play Mode debug buttons.
  - Non-destructive **Setup Wizard** that applies everything as a single Undo step.
  - Custom shader GUI.
- **Clean separation.** Separate `Runtime`, `Editor` and `Tests` assembly definitions. The runtime has no `UnityEditor` dependency.

## Requirements

| | |
|---|---|
| Unity | Unity 6 (developed and tested on **6000.2.12f1**) |
| Render pipeline | **URP 17** only. HDRP and the Built-in pipeline are **not supported**. |
| Input System | Optional. Only the sample scripts read input, and they also work with the legacy Input Manager. |
| Post-processing | Optional. Bloom makes the glow presets shine. The effect works without it. |
| Third-party dependencies | None |

## Getting started

This repository is a complete Unity project.

```bash
git clone https://github.com/JonhMarte/EffectGhos.git
```

1. Open the cloned folder with **Unity 6000.2.12f1** (or a compatible Unity 6 version) through Unity Hub.
2. Open `Assets/CaracolasGames/AfterimageFX/Samples/Scenes/AfterimageFX_Demo.unity` and press **Play**.

To use the tool in another URP project, copy `Assets/CaracolasGames/AfterimageFX/` into that project's `Assets/` folder. The `Assets/_DevTools/` folder only holds development utilities and is not part of the product.

## Quick start (5 minutes)

### Option A – Setup Wizard (recommended)

1. Select your character in the Hierarchy.
2. Open **Tools ▸ Caracolas Games ▸ Afterimage FX ▸ Setup Wizard**. You can also right-click the character and choose **Caracolas Games ▸ Afterimage FX Setup Wizard**.
3. Tick the child `SkinnedMeshRenderer` and `MeshRenderer` parts you want to capture.
4. Pick a profile, for example `AfterimageProfile_ClassicFighter`.
5. Optionally add the speed trigger, the dash trigger or the Animation Event bridge.
6. Click **Apply**. One Undo step reverts all of it. Your hierarchy is never moved or deleted.
7. Enter Play Mode and press **Spawn** in the controller's *Debug* section.

### Option B – Manually

1. **Add Component ▸ Caracolas Games ▸ Afterimage FX ▸ Afterimage Controller** on the character root.
2. Drag the main body `SkinnedMeshRenderer` into **Target Renderer**.
3. Assign a **Profile**.
4. Enable **Play On Enable** for a continuous trail, or call `Spawn()` / `Play()` from code.

## How it works

```
 Trigger                  AfterimageController        Capture                    Pool                  AfterimageInstance
 (manual / speed /   ──►  rules, limits, profile  ──► BakeMesh (skinned)    ──►  reuse finished   ──►  draws every piece,
  dash / anim event)      one ghost per frame         Transform (static)         ghosts, max N         fades via _GhostColor
```

- Each ghost is **one logical instance**. Its root sits at the pivot, which is the first captured renderer. Each part is a child that keeps its pose relative to the pivot, so the profile's offset and scale move the whole silhouette together.
- Each ghost **owns** the meshes it bakes. Static parts reference the source `sharedMesh` and never call `MeshFilter.mesh`.
- Finished ghosts go back to the pool instead of being destroyed.

## Components

All components live in the `CaracolasGames.AfterimageFX` namespace, under **Add Component ▸ Caracolas Games ▸ Afterimage FX**.

### Afterimage Controller

The main component. Only one is allowed per GameObject.

| Field | Description |
|---|---|
| Target Renderer | Main `SkinnedMeshRenderer`. It is also the pivot for the profile's Offset and Scale. |
| Additional Renderers | Other skinned parts of the same character, such as clothes, hair or armour. |
| Static Renderers | Rigid parts such as weapons, helmets or props. Their mesh is referenced, not copied. |
| Ignored Renderers | Parts that are never captured, even if they appear in the lists above. |
| Profile | Look, timing and limits. Empty uses the built-in default, which has no material and therefore no fade. |
| Intensity | Multiplies the opacity of new ghosts, from 0 to 1. At 0 no ghosts are spawned. |
| Play On Enable | Starts the continuous trail when the component is enabled. |
| Stop Mode | `LetGhostsFade` lets existing ghosts finish their fade. `ClearImmediately` hides them at once. |
| Prewarm | Creates Max Active Ghosts ghosts at startup. |
| Bake Scale Into Vertices | Bakes the Transform scale into the vertices. Leave it off unless a scaled rig looks wrong. |

### Speed Afterimage Trigger

Spawns ghosts while the character moves faster than a threshold. Because it uses hysteresis, it does not flicker around the threshold.

| Field | Description |
|---|---|
| Source | `MeasureTransform` measures the displacement of a Transform. `External` uses the values you pass to `SetSpeed()` / `SetVelocity()`. |
| Measured Transform | The Transform to measure. Empty uses this object's Transform. |
| Ignore Vertical | Jumps and falls do not count as speed. |
| External Timeout | External mode only. After this many seconds without `SetSpeed()`, the speed is treated as 0. |
| Start Speed / Stop Speed | Start and stop thresholds in m/s. Defaults: 6 and 4.5. |
| Min Active Time | Once started, ghosts keep spawning for at least this long. |
| Smoothing Time | Exponential smoothing time constant for the measured speed. |
| Max Plausible Speed | Faster jumps are treated as teleports and ignored. |
| Use Profile Interval / Custom Interval | Use the profile's spawn interval, or your own. |

### Afterimage Dash Trigger

Spawns a burst of ghosts while a dash lasts.

- **Dash Profile** (optional, for example *SpeedDash*) is used only during the dash. When the dash ends, the previous profile is restored. If another system changed the profile during the dash, that change is not overwritten.
- **Max Dash Duration** (default 1 s) ends any dash that is never closed.

### Afterimage Animation Event Bridge

Put this on the object that has the `Animator` or `Animation`. It finds the controller and the dash trigger in its parents. Add Animation Events that call these functions:

| Event function | Effect |
|---|---|
| `SpawnFromAnimationEvent` | Spawns one ghost. The spawn is deferred to `LateUpdate`, so it captures the pose already animated in that frame. |
| `PlayFromAnimationEvent` / `StopFromAnimationEvent` | Starts or stops the trail. |
| `BeginDashFromAnimationEvent` / `EndDashFromAnimationEvent` | Opens or closes a dash. |
| `DashFromAnimationEvent(float)` | Starts a timed dash with the duration in the event's Float parameter. |
| `SetIntensityFromAnimationEvent(float)` | Sets the intensity, from 0 to 1. |
| `SetProfileFromAnimationEvent(Object)` | Switches profile. Put an `AfterimageProfile` in the event's Object parameter. |

## Profiles and presets

Create a profile with **Create ▸ Caracolas Games ▸ Afterimage FX ▸ Profile**.

| Field | Description |
|---|---|
| Spawn Interval | Seconds between ghosts while playing. Minimum 0.01. |
| Duration | Lifetime of each ghost in seconds. |
| Use Unscaled Time | Keeps fading while `Time.timeScale` is 0, for example in pause menus or during hit-stop. |
| Material | Used for every submesh. It must expose `_GhostColor` to fade. Empty keeps the character's own materials. |
| Color | Tint. Its alpha scales the opacity. |
| Start / End Opacity | Opacity when the ghost appears and when it disappears. |
| Fade Curve | Shape of the fade over the ghost's normalised age. Empty means linear. |
| Offset / Offset Space / Scale | Displacement in metres (World or Local axes) and a uniform scale around the pivot. |
| Max Active Ghosts | Maximum ghosts alive per character, from 1 to 128. |
| Saturation Policy | What happens when the pool is full. `RecycleOldest` cuts the oldest ghost short and reuses it. `DiscardNew` skips new ghosts until one finishes. |

The controller's Inspector reports problems with the assigned profile, such as zero duration, invisible opacity, a material without `_GhostColor`, an empty curve or too little capacity.

### Included presets (`Assets/CaracolasGames/AfterimageFX/Presets`)

| Preset | Interval | Duration | Max | Look |
|---|---|---|---|---|
| **ClassicFighter** | 0.06 s | 0.30 s | 6 | Short warm trail, alpha blend |
| **CyberHologram** | 0.10 s | 0.60 s | 8 | Additive cyan, Fresnel rim, glow, scale 1.03 |
| **ShadowNinja** | 0.05 s | 0.40 s | 10 | Dark solid silhouettes, depth prepass |
| **SpeedDash** | 0.03 s | 0.25 s | 10 | Very frequent, short, pale additive streak |

## Ghost shader

The shader is `Caracolas Games/Afterimage FX/Ghost Unlit` (URP only).

| Property | Use |
|---|---|
| Blend Mode | **Alpha** for a translucent silhouette, **Additive** for holograms and energy effects. |
| `_GhostColor` | Fade contract. It is written per renderer through a `MaterialPropertyBlock`. |
| Glow Intensity | HDR multiplier. Combine it with Bloom. |
| Fresnel Rim, Rim Color, Rim Power, Core Opacity | Optional rim lighting. Core Opacity sets how opaque the centre is compared with the rim. |
| ZTest, Cull | Depth test and culling. |
| Depth Prepass | An extra pass (LightMode `SRPDefaultUnlit`) that writes depth before the colour pass, so inner faces are hidden. |

The main pass uses `ZWrite Off`, so transparent objects are sorted per object, not per pixel. Ghosts can intersect other transparent geometry. A custom shader also works if it exposes a `_GhostColor` colour property.

## Scripting API

```csharp
using CaracolasGames.AfterimageFX;
using UnityEngine;

public class AttackFx : MonoBehaviour
{
    [SerializeField] AfterimageController afterimage;
    [SerializeField] AfterimageProfile heavyProfile;
    [SerializeField] SpeedAfterimageTrigger speedTrigger; // Source = External
    [SerializeField] AfterimageDashTrigger dash;

    public void OnHeavyAttack()
    {
        afterimage.SetProfile(heavyProfile);
        afterimage.Play();
    }

    public void OnAttackEnd() => afterimage.Stop();

    public void OnHit()
    {
        if (!afterimage.Spawn())
            Debug.Log("No ghost: " + afterimage.LastSpawnResult);
    }

    public void OnDash() => dash.Dash(0.35f);

    void Update() => speedTrigger.SetVelocity(GetComponent<Rigidbody>().linearVelocity);
}
```

### `AfterimageController`

| Member | Description |
|---|---|
| `bool Spawn()` | Spawns one ghost now. Returns `false` on failure, and `LastSpawnResult` says why. |
| `Play()`, `Stop()`, `Stop(AfterimageStopMode)` | Continuous trail at the profile's spawn interval. |
| `ClearGhosts()` | Hides every ghost immediately. |
| `SetProfile(AfterimageProfile)` | Swaps the profile. `null` restores the default. The new limit applies immediately. |
| `SetIntensity(float)` | Sets the opacity multiplier for new ghosts. |
| `TargetRenderer` | The main renderer, readable and writable. |
| `SetAdditionalRenderers`, `AddRenderer`, `RemoveRenderer` | Manage skinned parts. `AddRenderer` fills the target first if it is empty. |
| `SetStaticRenderers`, `AddStaticRenderer`, `RemoveStaticRenderer` | Manage rigid parts. |
| `SetIgnored(Renderer, bool)`, `IsIgnored(Renderer)` | Exclude or include a part. |
| `FindUnassignedChildRenderers`, `FindUnassignedChildStaticRenderers` | List child renderers that are not assigned yet. Nothing is assigned. |
| `IsPlaying`, `IsConfigured`, `Profile`, `Intensity`, `UsesDefaultProfile` | Current state. |
| `ActiveGhostCount`, `SpawnCount`, `Stats` | Live ghosts, spawn counter and pool statistics. |
| `LastSpawnResult`, `LastCaptureStatus`, `LastCapturedPieceCount` | Diagnostics for the last spawn. |

`AfterimageSpawnResult` values: `Spawned`, `NotConfigured`, `NotInPlayMode`, `ControllerDisabled`, `ZeroIntensity`, `ZeroDuration`, `PoolFull`, `CaptureFailed`, `AlreadySpawnedThisFrame`, `FrameBudgetExceeded`.

### `AfterimageQuality` (project-wide limits)

| Member | Description |
|---|---|
| `MaxCapturesPerFrame` | Maximum ghost captures per frame across **all** characters. 0 = unlimited (default). Spawns over the budget return `FrameBudgetExceeded`, and a playing controller retries on the next frame. |
| `SpawnIntervalMultiplier` | Multiplies every spawn interval (controller, speed trigger and dash trigger). Clamped to 1–100. Default 1. |
| `CapturesThisFrame`, `HasCaptureBudget` | How much of this frame's budget has been used. |
| `ResetToDefaults()` | Restores the defaults. The values also reset when Play Mode starts. |

```csharp
// Example: lighter settings on mobile
if (Application.isMobilePlatform)
{
    AfterimageQuality.MaxCapturesPerFrame = 4;
    AfterimageQuality.SpawnIntervalMultiplier = 1.5f;
}
```



### Triggers

| Component | API |
|---|---|
| `SpeedAfterimageTrigger` | `SetSpeed(float)`, `SetVelocity(Vector3)`, `ResetMeasurement()` (call it after a manual teleport), `IsActive`, `CurrentSpeed`, `event Action<bool> ActiveChanged` |
| `AfterimageDashTrigger` | `BeginDash()`, `Dash(float seconds)`, `EndDash()`, `IsDashing`, `DashProfile`, `MaxDashDuration`, `Controller`, `event Action<bool> DashChanged` |
| `AfterimageAnimationEventBridge` | The `…FromAnimationEvent` methods listed above |

## Demo scene

Open `Assets/CaracolasGames/AfterimageFX/Samples/Scenes/AfterimageFX_Demo.unity` and press **Play**. A mannequin runs from side to side. Use the on-screen panel or these keys:

| Key | Action |
|---|---|
| Space | Spawn one ghost |
| T | Toggle the continuous trail |
| D | Dash for 0.35 s with the SpeedDash profile |
| C | Clear ghosts |
| ↑ / ↓ | Change speed (0–14 m/s). The speed trigger starts at 6 m/s and stops below 4.5 m/s. |
| Q / E | Change intensity |
| 1 – 4 | Select a preset |
| V | Show the compare row, with all four presets side by side |
| H | Show or hide the help panel |

The mannequin is a **code-generated placeholder**, with no third-party models or licences involved. It has five skinned parts and one static head, so each ghost captures six pieces. Its run cycle is procedural and uses no Animator. The *Hero* object is the reference setup: a controller, a speed trigger and a dash trigger.

## Performance notes

- The main cost is **one `BakeMesh` per skinned part per ghost**. Static parts are cheap because they only copy a Transform.
- The number of ghosts on screen at once is about `Duration / Spawn Interval`. Set **Max Active Ghosts** close to that value.
- **Prewarm** moves ghost creation out of gameplay. It runs in `Start`, so a controller added from code prewarms with the profile you assign right after `AddComponent`.
- Steady-state `Spawn()` and the control calls allocate **0 bytes** of managed memory (verified by tests).
- Use `AfterimageQuality.MaxCapturesPerFrame` to cap the worst-case frame when many characters trigger at once, and `SpawnIntervalMultiplier` to scale down every trail at once.
- Profiler markers: `AfterimageFX.Capture` and `AfterimageFX.Tick`.
- Fading never instances materials.
- Each visible part is one draw call. Additive blending and the depth prepass add fill-rate cost.
- In URP, renderers that use a `MaterialPropertyBlock` are not batched by the SRP Batcher. Check this in the Frame Debugger on your target device.
- **No FPS figures are published yet.** A reproducible benchmark (dev scene `Assets/_DevTools/Scenes/AfterimageFX_Benchmark.unity`, see [`DevNotes/Phase16_Profiling.md`](DevNotes/Phase16_Profiling.md)) will be run with the Unity Profiler on real hardware before v1.0.

## Troubleshooting

| Symptom | Fix |
|---|---|
| No ghost appears | Check **Last Spawn Result** in the controller's Debug section. The usual causes are `NotConfigured` (assign a Target Renderer), `ZeroIntensity` and `ZeroDuration`. |
| Ghost does not fade | The profile has no material, or its shader lacks `_GhostColor`. Use the included materials. |
| Inner faces are visible | Use Alpha blending with **Depth Prepass** on, as in the ShadowNinja preset. |
| Glow does not shine | Enable post-processing on the camera and add a Volume with Bloom. |
| A part is missing | The part is disabled, inactive, ignored, or a `MeshRenderer` without a `MeshFilter`. |
| Speed trigger flickers | Widen the gap between Start Speed and Stop Speed, or raise Min Active Time or Smoothing Time. |
| Ghost in the wrong place after a teleport | Call `ResetMeasurement()` after moving the character by hand. |
| Scaled rig looks wrong | Enable **Bake Scale Into Vertices**. |
| Dash never ends | Use `Dash(seconds)`, or keep **Max Dash Duration** above 0. |

## Repository layout

```
Assets/
├── CaracolasGames/AfterimageFX/       # The product
│   ├── Runtime/                       # CaracolasGames.AfterimageFX (no UnityEditor)
│   │   ├── Core/                      # AfterimageController, results, policies
│   │   ├── Capture/                   # SkinnedPoseCapture, StaticPoseCapture
│   │   ├── Rendering/                 # AfterimageInstance, fade
│   │   ├── Triggers/                  # Speed, dash, animation-event bridge, speed meter
│   │   ├── Profiles/                  # AfterimageProfile
│   │   └── Utilities/                 # Pool and helpers
│   ├── Editor/                        # Inspector, Setup Wizard, shader GUI
│   ├── Shaders/                       # AfterimageGhostUnlit.shader
│   ├── Materials/                     # Default and per-preset ghost materials
│   ├── Presets/                       # 4 AfterimageProfile assets
│   ├── Samples/                       # Demo scene, placeholder mannequin, example scripts
│   ├── Tests/                         # EditMode, Editor and PlayMode tests
│   └── Documentation/                 # Usage guide (PDF, Spanish)
├── _DevTools/                         # Development-only: generators, dev scene, test rig (not shipped)
DevNotes/                              # Per-phase development notes and audit (Spanish, not shipped)
```

## Running the tests

In the Editor, open **Window ▸ General ▸ Test Runner** and use **Run All** on the EditMode tab and then on the PlayMode tab.

From the command line, with the project closed in the Editor:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.2.12f1\Editor\Unity.exe" -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults edit.xml -logFile edit.log
& "C:\Program Files\Unity\Hub\Editor\6000.2.12f1\Editor\Unity.exe" -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testResults play.xml -logFile play.log
```

The tests cover:
- Null and destroyed references.
- Pose accuracy against a linear-blend-skinning reference.
- Multi-part and static capture.
- Repeated spawns.
- The fade curve and opacity values.
- Pool saturation policies.
- Profile swaps, including swaps during a dash.
- Play/Stop cycles.
- Character and part destruction.
- Scene unload.
- Mesh leak checks against a snapshot of live meshes.
- Setup Wizard Undo.
- Shader import and preset materials.
- Demo scene integrity.

## Known limitations

- URP only. HDRP and the Built-in pipeline are not supported.
- Transparent ghosts are sorted per object and can intersect other transparent geometry.
- Without a ghost material, or a shader exposing `_GhostColor`, ghosts appear but do not fade.
- The automated tests check data such as vertices, colour values, counts and references, not rendered pixels. **Visual quality, player builds (Mono/IL2CPP), mobile devices and performance have not been verified yet.**
- The demo mannequin is a deliberately simple placeholder, not marketing art.

## Documentation

- **Usage and implementation guide (Spanish, PDF):** [`Documentation/AfterimageFX_Guia_Uso_ES.pdf`](Assets/CaracolasGames/AfterimageFX/Documentation/AfterimageFX_Guia_Uso_ES.pdf)
- **QA matrix:** [`DevNotes/Phase15_QA_Matrix.md`](DevNotes/Phase15_QA_Matrix.md)
- **Per-phase development notes (Spanish):** [`DevNotes/`](DevNotes/) (not part of the package)
- The English buyer documentation is planned for v1.0.

---

© Caracolas Games. No license file has been added to this repository yet.
