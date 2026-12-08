# Fase 10 – Varios SkinnedMeshRenderer

Documento interno de desarrollo (no es documentación del comprador).

## Clases y archivos

| Archivo | Responsabilidad |
|---|---|
| `Runtime/Rendering/AfterimageInstance.cs` | Un fantasma = una raíz con **N piezas** (una por renderer). Nueva sobrecarga `CaptureFrom(IReadOnlyList<SkinnedMeshRenderer>, material, options, placement, out int capturedPieces)`, `VisiblePieceCount`, `PieceCapacity`, `GetPieceRenderer(i)`, `GetPieceMesh(i)` y `ReservePieces(n)`. `Mesh`, `Renderer` y `Piece` siguen apuntando a la pieza 0 (compatibilidad). |
| `Runtime/Capture/CaptureStatus.cs` | Nuevo valor `NoSources`: ninguna pieza se pudo capturar. |
| `Runtime/Core/AfterimageController.cs` | Campos `Additional Renderers` e `Ignored Renderers`. API: `AdditionalRenderers`, `IgnoredRenderers`, `SetAdditionalRenderers`, `AddRenderer`, `RemoveRenderer`, `SetIgnored`, `IsIgnored`, `FindUnassignedChildRenderers` y `LastCapturedPieceCount`. `IsConfigured` es verdadero si hay al menos un renderer. |
| `Editor/AfterimageRendererDiscovery.cs` | Menú contextual del componente: *Discover Child Renderers…*. Lista los candidatos y **solo los añade si el usuario confirma**, con Undo. Es el primer script del asmdef Editor, así que desaparece el aviso "no scripts". |
| `Samples/Scripts/Diagnostics/AfterimageDebugOverlay.cs` | Muestra `pieces`. |
| `Samples/Scenes/Dev_Ghosts.unity` | Nuevo rig "Multi Renderer" en (7, 0, -8): cuerpo, capa, pelo y espada, un escudo con el renderer desactivado y un aura ignorada. Usa el preset CyberHologram con Play On Enable. |
| `Tests/EditMode/AfterimageMultiCaptureTests.cs` | 12 tests de captura multi-pieza. |
| `Tests/PlayMode/AfterimageMultiRendererControllerTests.cs` | 10 tests del controller con varios renderers. |

## Diseño

- **Una instancia lógica:** todas las piezas son hijas de la misma raíz y comparten el ciclo de vida.
  - Las captura una sola llamada.
  - `Begin`/`Tick` escriben el mismo `_GhostColor` en todas las piezas en el mismo frame.
  - `Hide` las oculta todas.
  - El pool trata el fantasma como un único objeto.
  - Al destruir la raíz, `OnDestroy` libera la malla de cada pieza.
- **Pivote:** la raíz se coloca en la pose del **primer renderer capturado**: Target Renderer o, si está excluido, el siguiente de la lista. Cada pieza guarda su pose relativa a ese pivote. Así el *Offset* y la *Scale* del perfil mueven y escalan toda la silueta alrededor de un único punto, y las piezas no se separan entre sí.
- **Orden de captura:** primero Target Renderer y después Additional Renderers en el orden de la lista. Se omiten las entradas ignoradas, nulas o duplicadas.
- **Exclusión en el momento de capturar:** se omiten sin aviso los renderers desactivados, los de un GameObject inactivo, los que no tienen malla y los que aparecen en *Ignored Renderers*. *Ignored* tiene prioridad aunque el renderer también esté en otra lista. Si un objeto se vuelve a activar, entra en el siguiente fantasma.
- **Materiales:**
  - Sin material en el perfil, cada pieza conserva los materiales compartidos de su renderer, con un submesh por material y en el mismo orden.
  - Con material en el perfil (*override* explícito), todos los submeshes de todas las piezas usan ese material.
  - Nunca se instancian materiales.
- **Layer:** cada pieza copia el layer de su renderer.
- **Descubrimiento confirmado:**
  - `FindUnassignedChildRenderers` solo **lista** los SkinnedMeshRenderer hijos que no están asignados ni ignorados. Por defecto excluye los de GameObjects inactivos.
  - Asignar es un paso aparte (`AddRenderer` / `SetAdditionalRenderers`). En el Editor lo hace el diálogo después de confirmar.
  - En la Fase 12 el diálogo se sustituirá por una lista con casillas en el Inspector.
- **Un solo renderer:** se mantiene la ruta anterior, que conserva el motivo detallado del fallo (`RendererDisabled`, `GameObjectInactive`…). Con varios renderers, si no se captura ninguno el estado es `NoSources`.
- **Compatibilidad:** las escenas y prefabs existentes siguen funcionando. Las nuevas listas se crean vacías.

## Propiedad de recursos

| Recurso | Dueño | Liberación |
|---|---|---|
| Malla de cada pieza | `AfterimageInstance` | `OnDestroy` (también en Edit Mode, gracias a `[ExecuteAlways]`) |
| GameObject de cada pieza | Hijo de la raíz del fantasma | Se destruye con la raíz |
| Piezas sobrantes | Se ocultan y se guardan para reutilizarlas | Con la raíz |
| Renderers y materiales del personaje | Usuario | Nunca se modifican; las listas temporales se vacían tras cada captura para no retener referencias |

## Cómo probar

Automático (batch): EditMode 126/126 y PlayMode 61/61 en verde (22 tests nuevos).

Manual (escena `Samples/Scenes/Dev_Ghosts.unity`, Play):

1. Rig "Multi Renderer" (abajo a la derecha): cada fantasma debe incluir el cuerpo, la capa, el pelo y la espada, sin el escudo ni el aura grande. El overlay debe mostrar `pieces 4`.
2. Durante Play, activa el renderer de *Shield (renderer disabled)*: los fantasmas siguientes deben incluirlo (`pieces 5`).
3. Desactiva el GameObject *Hair*: los fantasmas siguientes salen sin pelo.
4. Quita *Aura (ignored)* de Ignored Renderers: los fantasmas siguientes incluyen el disco grande.
5. Desactiva el renderer del cuerpo: el pivote pasa a la capa y los fantasmas deben seguir en la posición correcta.
6. En otro objeto, añade el controller vacío y usa ⋮ > *Discover Child Renderers…*. Debe mostrar la lista; *Cancel* no cambia nada, *Add* los añade y Ctrl+Z lo deshace.

## Limitaciones

- No se ha comprobado visualmente en GPU (los tests corren con `-nographics`). La escena no se ha probado a mano.
- **Prewarm:** el pool crea fantasmas con una sola pieza. Las piezas extra se crean la primera vez que cada fantasma captura varios renderers, lo que supone algunas asignaciones durante los primeros spawns. Existe `ReservePieces(n)`, pero el pool todavía no lo llama. Se revisará en la Fase 16 (profiling).
- Cada pieza es un draw call por submesh. Un personaje con 6 renderers y 10 fantasmas son al menos 60 draw calls transparentes. Hay que documentarlo en el manual de rendimiento.
- Las piezas transparentes del mismo fantasma se ordenan por distancia entre sí. Con ZWrite Off pueden verse solapes en otro orden. Lo trata la Fase 13 (prepass de profundidad opcional).
- La compensación de escala del padre del fantasma supone un padre sin rotación con escala no uniforme. El contenedor del pool está en la raíz de la escena con escala 1.
- El descubrimiento de hijos usa `EditorUtility.DisplayDialog` (provisional hasta la Fase 12).

## Riesgos

- Si un renderer "adicional" pertenece a otro personaje (asignado por error), el fantasma lo incluirá en su posición real. No se valida la jerarquía, porque hay setups legítimos con accesorios fuera de la jerarquía del personaje.
- Si el usuario elimina un renderer asignado, queda una referencia nula en la lista. Se omite sin aviso. El Inspector de la Fase 12 debería señalarlo.
