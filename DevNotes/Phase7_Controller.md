# Fase 7 – AfterimageController y API pública

Documento interno de desarrollo (no es documentación del comprador).

## Clases y archivos

| Archivo | Responsabilidad |
|---|---|
| `Runtime/Core/AfterimageController.cs` | Fachada pública por personaje (*Add Component > Caracolas Games > Afterimage FX > Afterimage Controller*). Posee el pool. |
| `Runtime/Core/AfterimageSpawnResult.cs` | `AfterimageSpawnResult` (motivo de cada spawn) y `AfterimageStopMode`. |
| `Samples/Scripts/AfterimageKeyboardExample.cs` | Ejemplo externo: activa el efecto con teclas usando solo la API. Funciona con Input System o con el Input Manager clásico. |
| `Samples/Scripts/Diagnostics/AfterimageDebugOverlay.cs` | Muestra estado y contadores del controller sobre el personaje. |
| `Samples/Scenes/Dev_Ghosts.unity` | Cuatro rigs con `playOnEnable` (uno por preset) y un rig controlado por teclado. |
| `Tests/Shared/TestProfiles.cs` | Crea perfiles en tests PlayMode (sin `SerializedObject`) mediante `JsonUtility`. |
| ~~`CapturePreviewProbe`~~ | Eliminada: la sustituyen el controller y el overlay. |

## API pública

```csharp
bool Spawn();                          // un fantasma ahora (también en estado detenido)
void Play();                           // generación continua cada Spawn Interval del perfil
void Stop();                           // usa StopMode configurado
void Stop(AfterimageStopMode mode);    // LetGhostsFade | ClearImmediately
void ClearGhosts();                    // oculta todos sin cambiar el estado
void SetIntensity(float value);        // 0..1, multiplica la opacidad de los NUEVOS fantasmas
void SetProfile(AfterimageProfile p);  // null = perfil por defecto; límites al instante

bool IsPlaying { get; }
bool IsConfigured { get; }
float Intensity { get; }
AfterimageProfile Profile { get; }     // nunca null
bool UsesDefaultProfile { get; }
SkinnedMeshRenderer TargetRenderer { get; set; }
AfterimageStopMode StopMode { get; set; }
AfterimageSpawnResult LastSpawnResult { get; }
CaptureStatus LastCaptureStatus { get; }
int ActiveGhostCount { get; }
AfterimagePoolStats Stats { get; }
```

Cambio de firma respecto al brief: `Spawn()` devuelve `bool` (y deja el motivo en `LastSpawnResult`) en lugar de `void`, para que triggers y scripts sepan si se generó el fantasma. `SetSpeed` no está en el controller: pertenece al trigger de velocidad (Fase 8), porque el controller no calcula velocidad.

## Estados

| Estado | Entra con | Comportamiento |
|---|---|---|
| Stopped | inicio, `Stop()`, desactivar | Solo genera con `Spawn()`. Los fantasmas existentes siguen su fade (salvo ClearImmediately o desactivación). |
| Playing | `Play()`, activar con *Play On Enable* | Un fantasma cada *Spawn Interval*; como máximo uno por frame. El primero en el siguiente LateUpdate. |

- **Desactivar el componente:** pasa a Stopped y oculta todos los fantasmas (quedan en el pool).
- **Activarlo de nuevo:** solo vuelve a Playing si *Play On Enable* está marcado.
- **Destruirlo:** destruye fantasmas, meshes y contenedor.

## Resultados de `Spawn()`

| Resultado | Causa |
|---|---|
| `Spawned` | Fantasma creado |
| `NotConfigured` | Sin Target Renderer o destruido (un único aviso en Console) |
| `NotInPlayMode` | Llamado fuera de Play Mode |
| `ControllerDisabled` | Componente desactivado o GameObject inactivo |
| `ZeroIntensity` | Intensidad 0: no se captura nada |
| `ZeroDuration` | Duración del perfil 0 |
| `PoolFull` | Pool lleno con *Discard New* |
| `CaptureFailed` | Falló la captura (ver `LastCaptureStatus`, p. ej. renderer desactivado) |

## Configuración incompleta

- **Sin Target Renderer:** no se genera nada; un aviso por componente. No se busca automáticamente (el brief exige confirmación del usuario; llegará con el inspector de la Fase 12).
- **Sin Profile:** se usa un perfil por defecto creado en runtime (un aviso). No tiene material, así que los fantasmas usan los materiales del personaje y no se desvanecen salvo que su shader tenga `_GhostColor`.

## Orden de ejecución

La generación continua y el avance del fade ocurren en **LateUpdate**, después de que el Animator haya posado al personaje en ese frame. Un `Spawn()` llamado desde `Update` captura la pose del final del frame anterior (un frame de retraso). Para capturar exactamente la pose del frame, llama a `Spawn()` desde `LateUpdate`.

## Intensidad

`SetIntensity` afecta solo a los fantasmas nuevos: multiplica el alfa del color del perfil. Los que ya están en pantalla conservan su opacidad. A 0 no se captura nada (ahorra el BakeMesh).

## Pruebas automáticas

- **EditMode: 95 tests** (sin cambios).
- **PlayMode: 20 tests** (17 nuevos del controller): renderer ausente o destruido, perfil ausente, captura fallida, controller desactivado, duración 0, intensidad (escala y límites), cambio de perfil con recorte inmediato, Play/Stop en ambos modos, Play idempotente, desactivar/activar con y sin *Play On Enable*, destrucción del controller sin fantasmas huérfanos y destrucción del personaje con el controller activo.

## Prueba manual

1. Abre `Samples/Scenes/Dev_Ghosts.unity` y pulsa Play.
2. Fila trasera: cuatro rigs con estela continua (uno por preset), con estado y contadores encima.
3. Rig delantero (teclado):
   - **Espacio:** un fantasma.
   - **Mantener Shift izquierdo:** estela continua; al soltar, los fantasmas terminan su fade.
   - **Flecha arriba/abajo:** intensidad (se ve en la etiqueta y en la opacidad de los nuevos fantasmas).
   - **P:** siguiente preset.
   - **C:** borra los fantasmas.
4. Quita el *Target Renderer* de un controller en Play: un único aviso en Console y la etiqueta muestra `NotConfigured`.
5. Quita el *Profile*: un aviso y fantasmas con los colores originales, sin fade.
6. Desactiva y activa un controller de la fila trasera: vuelve a reproducirse (tiene *Play On Enable*). Borra un rig: su contenedor `Afterimages (...)` desaparece.
