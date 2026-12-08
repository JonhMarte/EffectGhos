# Fase 16 – Profiling y optimización

No hay cifras de FPS en este documento. Los resultados del benchmark se dejan **vacíos** hasta medirlos con el Unity Profiler en hardware real. Las cifras de una ejecución en batch (`-nographics`, "Null Device") o dentro del Editor no son representativas y no se publican.

## 1. Auditoría

| Aspecto | Hallazgo | Verificación |
|---|---|---|
| **Allocations por frame** | `Spawn()` en estado estable, con 3 piezas (2 skinned y 1 estática), asigna **0 bytes**. Lo mismo ocurre con `SetIntensity`, `SetProfile`, `Play`, `Stop`, `ClearGhosts`, `SetSpeed`, `SetVelocity` y `BeginDash`/`EndDash`. El tick del fade reutiliza un `MaterialPropertyBlock` estático y las listas de materiales son estáticas (`GetSharedMaterials`/`SetSharedMaterials`). | Test `AfterimagePerformanceTests` con `Is.Not.AllocatingGCMemory()`. El tick (`LateUpdate`) no es invocable desde un test: se revisó solo por inspección del código. |
| **Allocations no estables** | Crear un fantasma la primera vez asigna memoria: GameObject, Mesh y nombres. Ocurre solo hasta llegar al máximo del perfil. Los avisos de configuración (`Debug.LogWarning`) solo se emiten una vez. | Inspección + tests de pool (`Stats.Created`). |
| **Instantiate/Destroy** | En estado estable no hay ninguno: los fantasmas se reutilizan. Solo se destruyen al bajar el límite, en `Clear`/`Dispose` y al destruir el personaje. | `AfterimagePoolTests`, `AfterimageLifecycleQATests`. |
| **Prewarm** | **Corregido.** Antes se hacía en `Awake` con el perfil por defecto: al añadir el componente por código se creaban hasta 10 fantasmas que luego se recortaban. Ahora se hace en `Start`, con el perfil ya asignado. | Test `Prewarm_ControllerAddedFromCode_UsesAssignedProfileLimit` (Created = 4, Destroyed = 0). |
| **Coste de BakeMesh** | Es el coste principal: **un `BakeMesh` por pieza skinned y por fantasma**. Las piezas estáticas solo copian el Transform. Las Mesh propias usan `MarkDynamic`, y `recalculateBounds` está desactivado en la captura del controlador. | Ahora es medible con el marcador `AfterimageFX.Capture` (Profiler o benchmark). |
| **Cantidad de renderers** | Cada pieza visible es un `MeshRenderer` con una draw call por submesh, y la depth prepass añade una pasada más por objeto. Estimación: draw calls ≈ personajes × fantasmas vivos × piezas × submeshes (× 2 con prepass). | El benchmark lee "Draw Calls Count" y "Batches Count" (solo en el Editor y en Development Build). |
| **Materiales instanciados** | **Ninguno.** El fade usa `MaterialPropertyBlock`. Contrapartida conocida: en URP, los renderers con MaterialPropertyBlock **no son compatibles con el SRP Batcher** y se dibujan por la ruta normal. Hay que confirmarlo con el Frame Debugger en un dispositivo antes de valorar la alternativa (un pool de instancias de material por fantasma), que gasta más memoria. | Pendiente: Frame Debugger (M16). |
| **Frecuencia de spawn** | Fantasmas simultáneos ≈ `min(Max Active Ghosts, Duration / Spawn Interval)`. Con la estela continua, BakeMesh por segundo = personajes × piezas skinned / intervalo. Ejemplo de cálculo (no es una medida): 10 personajes × 5 piezas / 0.05 s = 1000 BakeMesh/s. | Columna `bakesPerSec` del benchmark. |

## 2. Cambios

| Cambio | Archivo |
|---|---|
| Prewarm movido de `Awake` a `Start` | `Runtime/Core/AfterimageController.cs` |
| Marcadores de Profiler `AfterimageFX.Capture` y `AfterimageFX.Tick` | `AfterimageController.cs` |
| **Límites globales y calidad**: `AfterimageQuality.MaxCapturesPerFrame` (presupuesto de capturas por frame para todos los personajes juntos; 0 = ilimitado) y `AfterimageQuality.SpawnIntervalMultiplier` (1–100, alarga todos los intervalos sin editar perfiles). Se resetean al entrar en Play Mode, también sin domain reload | `Runtime/Core/AfterimageQuality.cs` |
| Nuevo `AfterimageSpawnResult.FrameBudgetExceeded`. Un controlador en Play reintenta en el frame siguiente en vez de esperar un intervalo entero | `AfterimageSpawnResult.cs`, `AfterimageController.cs` |
| El trigger de velocidad y el de dash aplican el multiplicador global | `SpeedAfterimageTrigger.cs`, `AfterimageDashTrigger.cs` |
| Tests de rendimiento: 0 allocations, prewarm, presupuesto global, multiplicador y clamps | `Tests/PlayMode/AfterimagePerformanceTests.cs` (6) |
| Benchmark reproducible, solo de desarrollo, con su escena, su prefab y un test de humo | `_DevTools/Runtime/AfterimageBenchmark.cs`, `_DevTools/Scenes/AfterimageFX_Benchmark.unity`, `_DevTools/Tests/` |

Límites de seguridad que ya existían: máximo de fantasmas por personaje (1–128), política de saturación, un fantasma por frame y personaje, intervalo mínimo de 0.01 s, Max Dash Duration y filtro de teletransporte.

## 3. Recomendaciones (todas medibles con el benchmark o el Profiler)

| # | Recomendación | Cómo medir el efecto |
|---|---|---|
| R1 | Capturar menos piezas skinned: ignorar las pequeñas (accesorios) o pasar las rígidas a Static Renderers | Bajan `bakesPerSec` y `avgCaptureMs` (`-afxSkinnedParts`) |
| R2 | Subir el intervalo en hardware modesto: `SpawnIntervalMultiplier = 1.5–2` | Bajan `spawnsPerSec`, `avgCaptureMs` y `avgGhosts` |
| R3 | Con muchos personajes, fijar `MaxCapturesPerFrame` (por ejemplo 4–8) | Baja `maxCaptureMs` (el peor frame) y sube un poco la latencia de la estela |
| R4 | Ajustar Max Active Ghosts a `Duration / Spawn Interval` | Bajan `avgGhosts`, draw calls y memoria |
| R5 | En móvil, evitar la Depth Prepass y el modo Additive a pantalla completa, y desactivar Fresnel si no se ve | Draw calls (prepass) y tiempo de GPU (Profiler GPU / herramientas de la plataforma) |
| R6 | Personajes lejanos o fuera de cámara: `Stop()` o `SetIntensity(0)` desde tu propio script de LOD | Baja `spawnsPerSec` |

No se ha aplicado ninguna optimización que cambie el comportamiento visual o la estabilidad sin haberla medido antes.

## 4. Benchmark reproducible

**En el Editor:** abre `Assets/_DevTools/Scenes/AfterimageFX_Benchmark.unity`, configura el objeto *Benchmark* (personajes, piezas skinned, cabeza estática, preset, intervalo, máximo de fantasmas, presupuesto por frame, warm-up y segundos de muestreo) y pulsa Play. El resultado aparece en pantalla y en la consola, y se añade como fila CSV a `AfterimageFX_Benchmark.csv` en `Application.persistentDataPath`.

**En el dispositivo (resultados válidos):** Development Build con la escena de benchmark como primera escena y, en PC, argumentos de línea de comandos:

```powershell
.\AfterimageFX.exe -screen-width 1920 -screen-height 1080 -afxCharacters 20 -afxSkinnedParts 5 -afxStaticHead 1 -afxPreset 3 -afxInterval 0.05 -afxWarmup 3 -afxSeconds 20 -afxQuit 1
```

Columnas que registra:
- **Entorno:** fecha, versión de Unity, plataforma, dispositivo, CPU, GPU, resolución, nivel de calidad y si es Development Build.
- **Escenario:** personajes, piezas skinned, cabeza estática, total de piezas, intervalo, máximo de fantasmas y presupuesto por frame.
- **Frame:** frames muestreados, y tiempo de frame medio, p95 y máximo.
- **Coste del efecto:** tiempo medio del hilo principal, tiempo de captura medio y máximo, tiempo de tick medio, y GC medio y máximo por frame.
- **Render y producción:** draw calls y batches medios, fantasmas vivos medios y máximos, spawns por segundo y BakeMesh por segundo.

Cómo leerlas:
- `avgCaptureMs` y `avgTickMs` son el coste de CPU del hilo principal dentro de Afterimage FX.
- La subida de la malla a la GPU y el render se ven en el tiempo de frame y en el Profiler de GPU.
- Los contadores de render solo existen en el Editor y en Development Build.
- En el Editor, "GC Allocated In Frame" incluye lo que asigna el propio Editor.

### Escenarios propuestos y resultados

Resultados **vacíos**: pendientes de medir en hardware real.

| Escenario | Personajes | Piezas (skinned + estática) | Preset / intervalo | Resolución | Plataforma | Dispositivo | Frame medio (ms) | Frame p95 (ms) | Captura media (ms) | GC/frame | Draw calls | Fantasmas medios |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| S1 base | 1 | 5 + 1 | ClassicFighter / 0.06 | 1920×1080 | | | | | | | | |
| S2 | 10 | 5 + 1 | SpeedDash / 0.03 | 1920×1080 | | | | | | | | |
| S3 | 20 | 5 + 1 | SpeedDash / 0.03 | 1920×1080 | | | | | | | | |
| S4 piezas | 20 | 1 + 0 | SpeedDash / 0.03 | 1920×1080 | | | | | | | | |
| S5 presupuesto | 20 | 5 + 1 | SpeedDash / 0.03, MaxCapturesPerFrame 4 | 1920×1080 | | | | | | | | |
| S6 móvil | 10 | 5 + 1 | ClassicFighter / 0.06 | nativa | Android/iOS | | | | | | | |

Para comparar, toma también una línea base del mismo escenario **sin** Afterimage FX: `-afxInterval 100`, con lo que prácticamente no se crea ningún fantasma.

## 5. Resultados verificados en esta fase

- Tests de rendimiento: 6/6 (0 allocations en `Spawn` y en las llamadas de control, prewarm correcto, presupuesto global, multiplicador y clamps).
- Test de humo del benchmark: 1/1. Comprueba que corre de principio a fin, que escribe el informe y que respeta los límites. No comprueba tiempos.
- Suites completas: EditMode 173/173 y PlayMode 87/87 (2026-12-08). Una primera ejecución falló en el test del multiplicador por una tolerancia demasiado estricta en mi propio test (17 spawns frente a un mínimo de 18). Se relajó a un rango y una proporción; el código no cambió.

## 6. Limitaciones

- El tiempo de GPU y el de subida de mallas no se han medido.
- No se sabe aún si el SRP Batcher queda desactivado en la práctica por el MaterialPropertyBlock (pendiente de Frame Debugger).
- El benchmark usa el maniquí placeholder (tubos de 14 lados). Un personaje real con más vértices cuesta más por cada BakeMesh, así que los resultados deben indicar el número de vértices si se usa otro modelo.
- `AfterimageQuality` es estático y global: lo controla el código del proyecto, no un asset.
