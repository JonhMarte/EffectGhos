# Fase 15 – Tests y matriz de QA

Estados: **Aprobado** = ejecutado y pasado, **Fallido** = ejecutado y no pasado, **Pendiente** = todavía no ejecutado. Nada aparece como aprobado sin haberse ejecutado.

Entorno de la ejecución automatizada: Unity 6000.2.12f1, URP 17.2.0, Windows 11, batch mode `-nographics` (sin GPU), 2026-12-08.

## 1. Cómo ejecutar los tests automatizados

En el Editor: *Window ▸ General ▸ Test Runner* ▸ pestaña EditMode ▸ *Run All*. Después, pestaña PlayMode ▸ *Run All*.

Desde la línea de comandos (con Unity cerrado):

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.2.12f1\Editor\Unity.exe" -batchmode -nographics -projectPath D:\UnityProjects\AfterimageFX -runTests -testPlatform EditMode -testResults edit.xml -logFile edit.log
```

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.2.12f1\Editor\Unity.exe" -batchmode -nographics -projectPath D:\UnityProjects\AfterimageFX -runTests -testPlatform PlayMode -testResults play.xml -logFile play.log
```

Resultado de esta fase: **EditMode 173/173 · PlayMode 80/80** (ejecución completa del 2026-12-08).

Suites:

| Asmdef | Archivos |
|---|---|
| `Tests/EditMode` | Captura skinned, captura estática, instancia y multi-pieza, fade, pool, active set, perfiles, filtro de velocidad/histéresis |
| `Tests/Editor` | Setup Wizard, shader y materiales, integridad de la escena demo |
| `Tests/PlayMode` | Controller, multi-renderer, renderers estáticos, trigger de velocidad, dash y Animation Events, pool en escena, escena demo, **ciclo de vida QA (nuevo)** |

## 2. Matriz automatizada (requisitos del Prompt 15)

| # | Requisito | Tests representativos (archivo › test) | Estado |
|---|---|---|---|
| A1 | Referencias nulas | `SkinnedPoseCaptureTests` › NullRenderer, DestroyedRenderer, NullTarget, MissingSharedMesh · `AfterimageControllerTests` › NoRenderer_…, NoProfile_…, DestroyedRenderer_… · `AfterimageMultiCaptureTests` › NullAndDuplicateEntries_AreSkipped · `AfterimageDashAndEventTests` › Bridge_WithoutController_WarnsOnce · **`AfterimageLifecycleQATests` › Triggers_WithoutAnyController_DoNotThrow** | Aprobado |
| A2 | Captura de pose | `SkinnedPoseCaptureTests` › BindPose_…, BentPose_IsCaptured, CapturedPose_IsFrozen_…, ScaledParent_…, Submeshes_ArePreserved, SourceMesh_IsNotModified · `AfterimageInstanceTests` › Ghost_KeepsPose_WhileCharacterKeepsAnimating · `AfterimageStaticCaptureTests` › TryCapture_… | Aprobado |
| A3 | Varios renderers | `AfterimageMultiCaptureTests` (12) · `AfterimageMultiRendererControllerTests` (10) · `AfterimageStaticRendererControllerTests` (7) · `AfterimageDemoScenePlayTests` › Spawn_CapturesSixPieces | Aprobado |
| A4 | Spawn repetido | `AfterimageControllerTests` › SecondSpawnInSameFrame_IsSkipped, Play_SpawnsContinuously_… · `AfterimagePoolTests` › Stress_ThousandsOfSpawns_StayBounded · `AfterimageDashAndEventTests` › Dash_CombinedWithSpeedTrigger_AtMostOneGhostPerFrame | Aprobado |
| A5 | Fade | `AfterimageFadeTests` (15) · `AfterimageMultiCaptureTests` › Fade_IsSynchronisedAcrossPieces · `AfterimagePoolSceneTests` › Fade_RunsWithRealTime_AndRecycles | Aprobado (solo valores de `_GhostColor`; la imagen no se ha visto) |
| A6 | Pool lleno | `AfterimagePoolTests` › RecycleOldest_…, DiscardNew_…, LoweringMax_… · **`AfterimageLifecycleQATests` › PoolFull_DiscardNew_RejectsSpawns_WithoutGrowing** | Aprobado |
| A7 | Cambio de perfil | `AfterimageControllerTests` › SetProfile_AppliesLimitImmediately, SetProfileNull_ReturnsToDefault · `AfterimageDashAndEventTests` › DashProfile_… (4) · **`AfterimageLifecycleQATests` › SetProfile_WhilePlaying_KeepsPlaying_AndAppliesNewLimit** · `AfterimageDemoScenePlayTests` › SelectPreset_… | Aprobado |
| A8 | Stop/Play | `AfterimageControllerTests` › Play_SpawnsContinuously_StopLetsGhostsFade, StopClearImmediately_…, Play_IsIdempotent_…, Disable_StopsAndHides_… · **`AfterimageLifecycleQATests` › PlayStop_ManyCycles_PoolStaysBounded_NoLeaks** | Aprobado |
| A9 | Destrucción del personaje | `AfterimageInstanceTests` › DestroyingCharacter_DoesNotAffectExistingGhost · `AfterimageControllerTests` › DestroyingController_LeavesNoGhosts, DestroyingCharacter_ControllerKeepsRunningSafely · **`AfterimageLifecycleQATests` › FullLifecycle_DestroyCharacter_…, PartDestroyedMidTrail_…, DeactivatingCharacter_…** | Aprobado |
| A10 | Liberación de Mesh | `SkinnedPoseCaptureTests` › OwnedMesh_IsDontSave_AndSafeDestroyIsIdempotent · `AfterimageInstanceTests` › DestroyingGhost_ReleasesItsMesh · `AfterimagePoolTests` › Dispose_DestroysGhostsMeshesAndContainer_… · `AfterimageStaticCaptureTests` › SharedMesh_…_SurviveGhostDestruction · **`AfterimageLifecycleQATests` › FullLifecycle_… (compara las Mesh vivas con una instantánea previa)** | Aprobado |
| A11 | Cambio de escena | `AfterimagePoolSceneTests` › UnloadingScene_DestroysGhostsAndMeshes_PoolRecovers | Aprobado |
| A12 | Velocidad por Transform / externa | `SpeedAfterimageTriggerTests` (11) · `AfterimageSpeedFilterTests` (19) | Aprobado |
| A13 | Animation Event / Dash | `AfterimageDashAndEventTests` (19), incluido LegacyAnimation_EventCallsBridge_SpawnsGhost | Aprobado |
| A14 | Editor (Inspector, Wizard, Undo) | `AfterimageSetupTests` (10) | Aprobado |
| A15 | Shader importa sin errores; materiales y presets coherentes | `AfterimageShaderTests` (20 casos) | Aprobado (compilación y propiedades, no imagen) |
| A16 | Escena demo íntegra y funcional | `AfterimageDemoSceneTests` (6) · `AfterimageDemoScenePlayTests` (5) | Aprobado |
| A17 | Runtime sin UnityEditor | Revisión con `grep` de `Runtime/` y `Samples/Scripts`: 0 coincidencias. El asmdef Runtime no tiene referencias | Aprobado (estático). La compilación en un Player queda en M14 |

Tests nuevos en esta fase: `Tests/PlayMode/AfterimageLifecycleQATests.cs` (7). Montan un personaje completo (3 renderers skinned y 1 estático) y comprueban fugas contando las `Mesh` y `AfterimageInstance` vivas antes y después.

## 3. Matriz manual (necesita inspección visual, GPU o dispositivo)

Ninguno de estos casos se ha ejecutado, así que todos están **Pendiente**. Escena por defecto: `Samples/Scenes/AfterimageFX_Demo.unity`, salvo que se indique otra.

| # | Prueba | Pasos reproducibles | Resultado esperado | Estado |
|---|---|---|---|---|
| M1 | Un SkinnedMeshRenderer | Escena `Dev_Ghosts`, Play, Space varias veces mientras el personaje anima | La silueta conserva la pose del instante de captura, sin deformaciones ni saltos de posición | Pendiente |
| M2 | Cuerpo + ropa + cabello | Escena demo, Play, Space con el maniquí en mitad de la zancada. Repetir con el rig multi-renderer de `Dev_Ghosts` (capa, pelo, espada) | Todas las piezas aparecen juntas en el mismo fantasma y en la misma pose | Pendiente |
| M3 | Varios materiales/submeshes | `Dev_Ghosts`: perfil con material de fantasma y otro sin material (usa el original) | Con override, todos los submeshes usan el material del fantasma. Sin override se respetan los materiales de origen, sin fade (documentado) | Pendiente |
| M4 | Velocidad por Transform | Demo: ↑ hasta pasar 6 m/s, ↓ hasta bajar de 4.5 | La estela empieza por encima de 6 y se detiene por debajo de 4.5 sin parpadeo | Pendiente |
| M5 | Velocidad externa | `Dev_Ghosts` con `AfterimageExternalSpeedExample`, o un controlador propio que llame `SetSpeed` | Se comporta igual que M4 | Pendiente |
| M6 | Animation Event / Dash | Demo: tecla D. `Dev_Ghosts`: rig `Dev_DashEvents` | La ráfaga empieza en el frame del evento o al pulsar, y el perfil vuelve al anterior al terminar | Pendiente |
| M7 | Pool saturado | Demo: preset SpeedDash, velocidad 14, observar 30 s con Window ▸ Analysis ▸ Profiler (Memory) | El número de fantasmas no pasa del límite y la memoria de Mesh se estabiliza | Pendiente |
| M8 | Desactivar/destruir personaje | En Play, desactivar el Hero en la Hierarchy y después borrarlo | Los fantasmas desaparecen. El contenedor de fantasmas se vacía y no quedan objetos "Afterimage" huérfanos | Pendiente |
| M9 | Cambio de escena | En Play, cargar otra escena con `SceneManager.LoadScene` (o salir de Play) | Sin fantasmas, contenedores ni Mesh persistentes. Memory Profiler sin Mesh "Afterimage" | Pendiente |
| M10 | Aspecto de los 4 presets | Demo: V (fila de comparación) y teclas 1–4 | ClassicFighter cálido alpha. CyberHologram cian aditivo con borde y Bloom. ShadowNinja oscuro sin caras internas. SpeedDash estela pálida corta | Pendiente |
| M11 | Orden de transparencia | Fantasmas delante de partículas o agua transparentes | Comportamiento documentado en la Fase 13 (orden por distancia de objeto, puede haber cruces) | Pendiente |
| M12 | Inspector y Setup Wizard | Personaje nuevo: *Tools ▸ Caracolas Games ▸ Afterimage FX ▸ Setup Wizard*, aplicar, Ctrl+Z | Configura sin tocar la jerarquía. Un solo Undo lo revierte todo | Pendiente |
| M13 | Proyecto limpio | Proyecto URP nuevo de Unity 6, importar solo `Assets/CaracolasGames/AfterimageFX`, abrir la demo | Sin errores de consola. La demo funciona con Input System y con Input Manager clásico | Pendiente |
| M14 | Build de Player | Build Windows (Mono e IL2CPP) con la escena demo | Compila sin referencias a UnityEditor y la demo funciona en el ejecutable | Pendiente |
| M15 | Dispositivo móvil / GPU de gama baja | Build Android o iOS con la demo | Shader válido y sin errores de keyword. Rendimiento según la Fase 16 | Pendiente |
| M16 | Rendimiento | Ver la Fase 16 (benchmark reproducible) | Sin cifras inventadas | Pendiente |

## 4. Observaciones de esta fase

- **Prewarm con el perfil por defecto al añadir el componente por código.** `AddComponent<AfterimageController>()` ejecuta `OnEnable` (y su prewarm) antes de que el código pueda llamar a `SetProfile`. Con el perfil por defecto se crean hasta 10 fantasmas, y `SetProfile` recorta después al límite nuevo. No hay fuga (los recortados se destruyen y `Created - Destroyed` respeta el límite), pero son creaciones que se desperdician. Ocurre solo al añadir el componente en runtime, no en una escena configurada desde el Inspector. Queda para la Fase 16, con la opción de diferir el prewarm al primer `Spawn`/`Play`.
- `Stats.Created` es acumulativo. Los tests comparan fantasmas vivos (`Created - Destroyed`).

## 5. Limitaciones del QA

- Todo lo automatizado corre sin GPU (`-nographics`). Los tests comprueban datos (vértices, valores de `_GhostColor`, conteos, referencias), no píxeles.
- No hay tests de imagen ni capturas de referencia.
- No se ha probado un Player build ni dispositivos (M14, M15).
- La comprobación de fugas usa `Resources.FindObjectsOfTypeAll<Mesh>()` dentro del Editor. No sustituye una pasada con el Memory Profiler en un build (M7, M9).
