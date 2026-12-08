# Fase 6 – Object pooling y límites

Documento interno de desarrollo (no es documentación del comprador).

## Clases y archivos

| Archivo | Responsabilidad |
|---|---|
| `Runtime/Utilities/AfterimagePool.cs` | Reutiliza siluetas de un personaje, aplica `MaxActive` y la política de saturación, y lleva contadores de depuración (`AfterimagePoolStats`). |
| `Runtime/Core/AfterimageSaturationPolicy.cs` | `RecycleOldest` (por defecto) o `DiscardNew`. |
| `Runtime/Core/AfterimageActiveSet.cs` | Nuevo: `TryTakeOldest`, `Contains`, `RemoveDestroyed`. |
| `Runtime/Profiles/AfterimageProfile.cs` | Nuevo campo *Saturation Policy*. |
| `Samples/Scripts/Diagnostics/CapturePreviewProbe.cs` | Usa el pool, precalienta y muestra contadores en la vista Game. |
| `Tests/Shared/` | `TestRig` compartido entre EditMode y PlayMode (asmdef solo con `UNITY_INCLUDE_TESTS`). |
| `Tests/PlayMode/` | Primer ensamblado de pruebas PlayMode. |

## Flujo por spawn

```
pool.TryAcquire(out ghost)      // inactiva, nueva, o la más antigua reciclada; false si DiscardNew y lleno
ghost.CaptureFrom(...)          // hornea en el mesh propio de esa silueta
ghost.Begin(fade)
pool.Activate(ghost)            // si no se está reproduciendo (fallo, duración 0) vuelve al pool
...
pool.Tick()                     // cada frame: las terminadas vuelven al pool, ocultas
```

## Políticas de saturación

| Política | Al pedir una silueta con el pool lleno | Resultado visual |
|---|---|---|
| Recycle Oldest | La más antigua se corta y se reutiliza para la nueva | Estela continua pero más corta |
| Discard New | La petición se descarta (`Stats.Discarded++`) | Las antiguas viven entera su vida; huecos en la estela |

El brief listaba "descartar nuevo" y "no generar" por separado: ambas significan no crear la silueta, así que son una única opción.

## Propiedad y seguridad de meshes

- Cada `AfterimageInstance` posee **un mesh durante toda su vida**; el pool nunca crea ni comparte meshes.
- Una silueta solo se reutiliza después de ocultarse y salir del conjunto activo, así que dos siluetas visibles no pueden compartir mesh (comprobado en la prueba de estrés).
- Tamaño acotado: activas + inactivas ≤ `MaxActive`. Bajar el límite destruye en el acto las más antiguas activas y las inactivas sobrantes.

## Jerarquía y escenas

- Las siluetas cuelgan de un contenedor en la raíz de la escena activa (`Afterimages (<nombre>)`), nunca del personaje (si no, le seguirían).
- **Cambio de escena:** al descargar la escena del contenedor se destruyen las siluetas y, por su `OnDestroy`, sus meshes. El pool detecta los objetos destruidos, deja de contarlos y crea un contenedor nuevo en la siguiente petición.
- **Destrucción del dueño:** `Dispose()` destruye todas las siluetas, sus meshes y el contenedor; es idempotente y después rechaza peticiones.
- **Desactivación del dueño:** `ReleaseAll()` oculta todas las siluetas y las conserva en el pool.
- `Clear()` destruye todo pero deja el pool utilizable.

## Error encontrado durante la fase

La primera versión comprobaba `activas + inactivas ≥ máximo` al devolver una silueta al pool. Durante `Tick`/`ReleaseAll` el conjunto activo aún cuenta las siluetas que está liberando, así que el pool destruía siluetas válidas y luego creaba otras: la prueba de estrés con *Discard New* creó 983 siluetas con límite 10. Se eliminó esa comprobación (mover de activa a inactiva no aumenta el total) y el recorte quedó solo en `EnforceLimit`.

## Rendimiento (sin medir todavía)

- Con *prewarm*, tras el arranque no hay `Instantiate`/`Destroy` ni meshes nuevos.
- `TryTakeOldest` desplaza la lista (O(n), n ≤ 128). Aceptable; revisar en la Fase 16 si el Profiler lo señala.
- Los contadores en pantalla de la sonda generan basura (strings en OnGUI): solo para diagnóstico.

## Pruebas automáticas

- **EditMode: 95 tests** (16 nuevos de pool). Prueba de estrés: 3000 spawns a 120 Hz, vida 0,25 s, límite 10:
  - Recycle Oldest: creadas 10, recicladas 2990, descartadas 0.
  - Discard New: creadas 10, recicladas 0, descartadas 2000.
  - En ambos casos: nunca más de 10 activas ni más de 10 meshes distintos, y ningún mesh compartido entre siluetas activas.
- **PlayMode: 3 tests**: descarga de escena (meshes liberados y el pool se recupera), `Dispose` sin objetos huérfanos, fade con tiempo real y reciclaje.

## Prueba manual

1. Abre `Samples/Scenes/Dev_Ghosts.unity` y pulsa Play. Encima de cada rig se ven los contadores: `active x/max`, `pooled`, `created`, `recycled`, `discarded`.
2. Comprueba que `created` deja de crecer tras el arranque (prewarm) y que `active` nunca supera el máximo.
3. En un preset, baja *Max Active Ghosts* durante Play: la estela se acorta al instante y `created` no aumenta.
4. Cambia *Saturation Policy* a *Discard New* con un máximo bajo (por ejemplo 3): aparecen huecos y sube `discarded`.
5. Desactiva la sonda: las siluetas desaparecen y siguen en el contenedor (ocultas). Borra el rig: el contenedor desaparece.
6. Abre el Profiler (CPU, *GC Alloc*) con los contadores desactivados (*Show Debug Counters* off): tras el arranque, el spawn no debería asignar memoria. Pendiente de medir.
