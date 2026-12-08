# Fase 11 – MeshRenderer estático

Documento interno de desarrollo (no es documentación del comprador).

## Clases y archivos

| Archivo | Responsabilidad |
|---|---|
| `Runtime/Capture/StaticPoseCapture.cs` | **Ruta separada** de la captura skinned. Valida un `MeshRenderer` + `MeshFilter` y registra su malla y su Transform. No hornea nada. |
| `Runtime/Rendering/AfterimageInstance.cs` | Nueva sobrecarga `CaptureFrom(skinned, statics, material, options, placement, out pieces)`. Las piezas estáticas dibujan la malla de origen por referencia. Nuevos `OwnsPieceMesh(i)`; `GetPieceMesh(i)` devuelve la malla que se dibuja. Un fantasma nunca se captura a sí mismo. |
| `Runtime/Core/AfterimageController.cs` | Lista opcional *Static Renderers*. API: `StaticRenderers`, `SetStaticRenderers`, `AddStaticRenderer`, `RemoveStaticRenderer` y `FindUnassignedChildStaticRenderers`. *Ignored Renderers* ahora acepta cualquier `Renderer`, y `SetIgnored`/`IsIgnored` reciben un `Renderer`. |
| `Editor/AfterimageRendererDiscovery.cs` | Dos comandos con confirmación y Undo: *Discover Child Skinned Renderers…* y *Discover Child Static Renderers…*. |
| `Samples/Scenes/Dev_Ghosts.unity` | El rig "Multi Renderer" añade un casco estático, dos hombreras que **comparten la misma malla** y una linterna estática con el GameObject inactivo. |
| `Tests/EditMode/AfterimageStaticCaptureTests.cs` | 11 tests. |
| `Tests/PlayMode/AfterimageStaticRendererControllerTests.cs` | 7 tests. |

## Decisión: referencia, no copia

| Pregunta | Respuesta |
|---|---|
| ¿Se duplica la malla? | **No.** La pieza asigna `MeshFilter.sharedMesh` de la fuente a su propio MeshFilter. Nunca se usa `MeshFilter.mesh`, que crearía una copia sin dueño. |
| ¿Se modifica la original? | **No.** Solo se leen `sharedMesh`, `vertexCount` y `subMeshCount`. Hay tests que comprueban que los vértices y el MeshFilter de la fuente siguen iguales. |
| ¿Quién la posee y libera? | **El usuario** (o el AssetDatabase). El fantasma nunca la destruye: hay tests que destruyen el fantasma y el controller y comprueban que la malla sigue viva. |
| ¿Y la malla propia de la pieza? | Cada pieza conserva su malla propia para cuando capture un skinned. Al ocultar una pieza, su MeshFilter vuelve a esa malla propia, así que el pool no retiene referencias a mallas del usuario. |

**Por qué referencia:** una pieza rígida no cambia de forma; copiarla costaría memoria y tiempo en cada fantasma sin aportar nada. Además funciona con mallas sin *Read/Write* activado, que no se pueden copiar en una build.

**Consecuencias, documentadas:**

- Si un script modifica esa malla después, los fantasmas que ya están en pantalla muestran el cambio.
- Si la malla se destruye, esos fantasmas no dibujan nada, sin errores (hay un test para esto).

Para piezas que cambian de forma hay que usar un SkinnedMeshRenderer.

## Diseño

- **Una instancia lógica mixta:**
  - Primero se capturan los skinned (Target y después Additional) y luego los estáticos, en el orden de su lista.
  - El pivote es el primer renderer capturado, sea del tipo que sea.
  - Fade, ocultación, pool y limpieza son comunes a todas las piezas, como en la Fase 10.
- **Exclusión:** se omiten los renderers desactivados, los GameObjects inactivos, los que no tienen MeshFilter o malla, las mallas vacías, los ignorados, los nulos, los duplicados y las piezas del propio fantasma.
- **Submeshes:** se conservan los materiales de la fuente (uno por submesh, en el mismo orden). Con material en el perfil, ese material se aplica a todos los submeshes.
- **Escala:** la pieza usa la `lossyScale` del Transform. Las opciones `BakeScaleIntoVertices` y `RecalculateBounds` solo afectan a los skinned.
- **Compatibilidad:** `ignoredRenderers` pasa de `List<SkinnedMeshRenderer>` a `List<Renderer>`. Las referencias serializadas se mantienen porque el tipo se amplía; la escena regenerada lo confirma. Las llamadas existentes a `SetIgnored(skinned, …)` siguen compilando.

## Cómo probar

Automático (batch): EditMode 137/137 y PlayMode 68/68 en verde (18 tests nuevos).

Manual (escena `Dev_Ghosts`, Play, rig "Multi Renderer"):

1. Los fantasmas incluyen el casco y las dos hombreras; el overlay muestra `pieces 7`.
2. Activa *Lantern (static, inactive)*: los fantasmas siguientes incluyen la linterna (`pieces 8`).
3. Añade *Helmet (static)* a Ignored Renderers: desaparece de los fantasmas siguientes.
4. Comprueba en el Inspector que las hombreras siguen usando la malla Cube integrada y que no aparece ninguna "(Instance)".
5. En un objeto con hijos estáticos, usa ⋮ > *Discover Child Static Renderers…* y comprueba que Cancel, Add y Ctrl+Z funcionan.

## Limitaciones

- No se ha comprobado visualmente en GPU (los tests corren con `-nographics`). La escena no se ha probado a mano.
- Los `MeshRenderer` con `additionalVertexStreams` (por ejemplo, vertex paint) se dibujan sin esos streams.
- No hay soporte para `SpriteRenderer`, `LineRenderer` ni partículas: solo MeshFilter + MeshRenderer.
- La captura estática no tiene la ruta "un solo renderer" con motivo detallado. Si todas las piezas fallan, el estado es `NoSources`; el motivo exacto se obtiene con `StaticPoseCapture.Validate`.
- Los problemas de draw calls y ordenación de la Fase 10 también afectan a estas piezas.

## Riesgos

- Una malla compartida que se modifica en runtime (procedural) cambia también en los fantasmas visibles. Está documentado; si un comprador lo necesita, habría que añadir un modo "copiar" (requiere Read/Write).
- Las mallas combinadas por *Static Batching* no se mueven, y en esta ruta solo tiene sentido usar piezas que se mueven con el personaje. Un renderer con static batching muestra su malla combinada: no está probado y no se recomienda.
