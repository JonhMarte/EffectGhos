# Fase 2 – Captura de SkinnedMeshRenderer

Documento interno de desarrollo (no es documentación del comprador).

## Clases

| Archivo | Responsabilidad |
|---|---|
| `Runtime/Capture/SkinnedPoseCapture.cs` | Valida y hornea la pose actual con `BakeMesh(mesh, useScale)` en un Mesh del llamador. No crea ni destruye meshes. |
| `Runtime/Capture/CapturedPose.cs` | Resultado: Mesh horneado + posición, rotación y escala para dibujarlo en el mundo. No posee el Mesh. |
| `Runtime/Capture/CaptureOptions.cs` | `BakeScaleIntoVertices`, `RecalculateBounds`, `AllowDisabledRenderer`. Usar `CaptureOptions.Default`. |
| `Runtime/Capture/CaptureStatus.cs` | Motivo de fallo. En cualquier fallo el Mesh destino no se toca. |
| `Runtime/Utilities/AfterimageObjectUtility.cs` | `CreateOwnedMesh` (DontSave + MarkDynamic) y `SafeDestroy` (Destroy/DestroyImmediate según modo, idempotente). |
| `Samples/Scripts/Diagnostics/CapturePreviewProbe.cs` | Solo para probar la Fase 2 a ojo. Se sustituirá en la Fase 3. |

## Decisiones

- **Espacio:** `BakeMesh` escribe en el espacio local del Transform del renderer, independientemente de `rootBone` (que solo afecta a los bounds). La pose usa siempre `renderer.transform`.
- **Escala (verificado por tests en 6000.2.12f1):** `BakeMesh(mesh, useScale: true)` hornea los vértices SIN la escala del Transform (espacio local real) y `useScale: false` la incluye; es lo contrario de lo que sugiere el nombre. La API lo oculta con `BakeScaleIntoVertices`: `false` (por defecto) = vértices en espacio local y la pose lleva `lossyScale`; `true` = escala en los vértices y pose con escala 1. Escalas no uniformes con rotaciones intermedias (cizalla) no se pueden representar con un TRS: riesgo documentado.
- **Propiedad:** quien crea el Mesh destino lo destruye. Reutilizar el mismo Mesh sobrescribe la pose anterior (base del pooling de la Fase 6).
- **Protección del asset:** se rechaza hornear en el propio `sharedMesh` del renderer.
- **Renderer desactivado:** se rechaza por defecto; `AllowDisabledRenderer` lo permite. Un GameObject inactivo se rechaza siempre.
- **Submeshes y blend shapes:** se conservan la disposición de submeshes y los pesos actuales de blend shapes.

## Prueba automática

Unity > Window > General > Test Runner > EditMode > `CaracolasGames.AfterimageFX.Tests.EditMode` > Run All.
Usa un rig procedural de dos huesos y dos submeshes; no necesita modelos.

## Prueba manual

1. Abre `Assets/Scenes/SampleScene`.
2. Arrastra a la escena un personaje con `SkinnedMeshRenderer` y un `Animator` reproduciendo una animación (por ejemplo, un FBX propio de prueba; no se incluye en el paquete).
3. Crea un GameObject vacío, añade **Capture Preview Probe** y asigna el `SkinnedMeshRenderer` del cuerpo en *Target*.
4. Pulsa Play. Cada 0,5 s aparece una copia estática de la pose; se mantienen 5.
5. Comprueba:
   - Cada copia coincide con la pose del personaje en ese instante (sin deformaciones ni desplazamientos).
   - Las copias no se mueven aunque el personaje siga animándose.
   - Cambia la escala del personaje (uniforme y no uniforme) y repite con *Bake Scale Into Vertices* activado y desactivado.
   - Con un personaje de varios materiales, cada submesh muestra su material.
   - Desactiva el renderer: la Console muestra `RendererDisabled` y no aparecen copias.
   - Sal de Play: la jerarquía no conserva objetos `Capture Preview`.
6. Con la sonda activa, abre el Memory Profiler o `Window > Analysis > Profiler > Memory` y verifica que el número de meshes no crece al seguir capturando (se mantiene en el límite).
