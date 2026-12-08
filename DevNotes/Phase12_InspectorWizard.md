# Fase 12 – Inspector y Setup Wizard

Documento interno de desarrollo (no es documentación del comprador).

## Clases y archivos (todo en `Editor/`, asmdef `CaracolasGames.AfterimageFX.Editor`, solo Editor)

| Archivo | Responsabilidad |
|---|---|
| `Editor/AfterimageSetup.cs` | Lógica sin interfaz, pública y testeable: `AfterimageSetupOptions`, `Validate`, `Apply`, `FindCandidates`, `FindAnimator`, `AppendUnique` y `RemoveNullEntries`. |
| `Editor/AfterimageControllerEditor.cs` | Inspector de `AfterimageController` con secciones plegables: **Capture**, **Profile**, **Playback**, **Triggers** y **Debug**. Admite edición múltiple. |
| `Editor/AfterimageSetupWizard.cs` | Ventana *Tools > Caracolas Games > Afterimage FX > Setup Wizard*. También se abre con clic derecho en la jerarquía (*Caracolas Games > Afterimage FX Setup Wizard*) y con el botón del Inspector. |
| `Tests/Editor/` | Nuevo asmdef de tests de Editor y 10 tests (se ejecutan con la plataforma EditMode). |
| ~~`Editor/AfterimageRendererDiscovery.cs`~~ | Eliminado. Los diálogos provisionales de las Fases 10 y 11 se sustituyen por la lista con casillas del Inspector. |

Runtime sigue sin referenciar UnityEditor y no se ha añadido ninguna dependencia.

## Inspector

- **Capture:**
  - Muestra Target, Additional, Static e Ignored Renderers, más *Bake Scale Into Vertices*.
  - Avisa cuando no hay ningún renderer asignado.
  - Cuenta las entradas vacías o perdidas y ofrece un botón **Remove** para quitarlas.
  - Informa de los renderers asignados que no son hijos del objeto.
  - **Find Child Renderers…** abre una lista con casillas, separada en Skinned y Static. Tiene *Include Inactive*, All y None, y los renderers desactivados aparecen marcados. **No asigna nada** hasta pulsar *Add Selected*; *Cancel* lo descarta. Si Target está vacío, el primer skinned marcado pasa a ser el Target.
- **Profile:** muestra los avisos de validación del perfil (`GetValidationIssues`) y un resumen con intervalo, vida y fantasmas simultáneos. Si no hay perfil asignado, avisa.
- **Playback:** Play On Enable, Stop Mode y Prewarm.
- **Triggers:** estado de Speed, Dash y Animation Event Bridge, cada uno con un botón *Add* (con Undo). El bridge se añade en el GameObject del Animator si lo encuentra. Incluye el botón *Open Setup Wizard*.
- **Debug:** solo funciona en Play Mode. Muestra estado, último resultado, piezas y estadísticas del pool, con botones Spawn, Play/Stop y Clear. Se repinta mientras la sección está abierta en Play Mode.
- Todos los cambios pasan por `SerializedObject`/`SerializedProperty`, así que funcionan Undo, los overrides de prefab y la edición múltiple. Las secciones Triggers y Debug solo aparecen al editar un único objeto.

## Setup Wizard

1. **Character:** elige el root; por defecto, la selección actual.
2. **Renderers:** lista con casillas de skinned y estáticos, con *Include Inactive* y *Rescan*. Si el root ya tiene un controller, se marcan los renderers que ya usa y los ignorados quedan sin marcar.
3. **Look:** campo de perfil, un botón por cada preset del proyecto y Play On Enable.
4. **Triggers:** Speed (con su fuente), Dash (con su perfil de dash) y Animation Event Bridge (en el objeto del Animator).
5. **Review:** errores (bloquean Apply), avisos y un resumen de lo que se va a hacer.

**Apply:**

- Es **un único paso de Undo** ("Afterimage FX Setup").
- **Reutiliza** los componentes existentes y nunca los duplica.
- **No crea, mueve ni borra GameObjects.**
- **No crea ni modifica assets.**
- Las listas de renderers del controller se **sustituyen** por la selección; el resumen lo indica.
- Si no se elige perfil, se conserva el que ya tuviera el controller.

**Validaciones:**

- Errores (bloquean Apply): no hay root; el root es un prefab del panel Project (hay que abrirlo en Prefab Mode o usar una instancia de escena); no hay ningún renderer marcado; el objeto del bridge está en otra escena.
- Avisos: no hay perfil; hay renderers fuera del root; el objeto del bridge no tiene Animator ni Animation.

## Cómo probar

Automático (batch):

- EditMode 147/147 en verde, que incluye los 10 tests nuevos de Editor: Apply completo, un solo paso de Undo, reutilización sin duplicados, que no es destructivo (jerarquía, perfil y mallas sin cambios), que descarta nulos y duplicados, que no aplica nada si hay errores, Validate, FindCandidates, edición de listas serializadas y que se usa el Inspector personalizado.
- PlayMode 68/68 en verde.

La interfaz (OnGUI) **no tiene tests automáticos**. Pruebas manuales:

1. Abre `Dev_Ghosts`, selecciona *Rig - Multi Renderer* y comprueba que el Inspector muestra las 5 secciones.
2. Quita la capa de Additional Renderers y pulsa *Find Child Renderers…*: debe aparecer la capa marcada y el escudo como "(disabled…)". Prueba Cancel (no cambia nada), Add Selected y después Ctrl+Z.
3. Pon una entrada vacía en Static Renderers: debe aparecer el aviso; *Remove* la quita y Ctrl+Z la devuelve.
4. Crea un objeto vacío con un SkinnedMeshRenderer hijo y abre el Wizard (clic derecho > Caracolas Games > …). Marca un preset y los tres triggers, aplica y comprueba los componentes. Un solo Ctrl+Z debe dejarlo todo como estaba.
5. Ejecuta el Wizard dos veces sobre el mismo objeto: no debe haber componentes duplicados.
6. En Play Mode, abre la sección Debug y prueba Spawn, Play/Stop y Clear.
7. Selecciona dos controllers a la vez y cambia Intensity: debe cambiar en ambos.
8. Arrastra un prefab desde Project al Wizard: debe salir el error de prefab asset.

## Limitaciones

- La interfaz no se ha probado a mano todavía.
- El Wizard sustituye las listas de renderers; no las fusiona. Está indicado en el resumen.
- El Wizard no crea perfiles nuevos: hay que elegir uno existente (por ejemplo, un preset). Crear assets queda fuera, para que el Wizard no sea destructivo.
- La sección Triggers solo detecta los triggers que están en el mismo GameObject que el controller, y bridges en hijos. Un bridge en un padre o en otro objeto aparece como "none".
- Al añadir un trigger desde el Inspector, su campo `controller` queda vacío y se resuelve en `Awake` buscando en el mismo GameObject. El Wizard sí lo asigna explícitamente.

## Riesgos

- `Undo.PerformUndo` en los tests actúa sobre el historial global del Editor. En batch no importa; en una sesión interactiva, ejecutar los tests añade y deshace pasos en el historial del usuario.
- Los nombres de campo serializados (`targetRenderer`, `additionalRenderers`…) están escritos como texto en el Editor. Renombrarlos sin `FormerlySerializedAs` rompería el Inspector; los tests de Editor lo detectarían.
