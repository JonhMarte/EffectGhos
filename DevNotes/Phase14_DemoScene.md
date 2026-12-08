# Fase 14 – Escena demo para compradores

## Qué se entrega

Escena `Samples/Scenes/AfterimageFX_Demo.unity`: un personaje que corre de lado a lado, controles en pantalla y por teclado para disparar el efecto, simular velocidad y dash, cambiar presets y comparar los 4 presets a la vez.

## Abrir la escena

1. Abrir `Assets/CaracolasGames/AfterimageFX/Samples/Scenes/AfterimageFX_Demo.unity`.
2. Pulsar Play. El panel de la izquierda tiene todos los controles. El de la derecha explica cómo está configurado el componente (se oculta con H).

Requisitos: URP con post-procesado activo en el Renderer (viene así por defecto). El Bloom solo hace falta para el brillo de CyberHologram y SpeedDash. Sin Bloom el efecto funciona igual, pero brilla menos.

## Controles

| Tecla | Botón | Acción |
|---|---|---|
| Space | Spawn one ghost | `AfterimageController.Spawn()` |
| T | Trail on/off | `Play()` / `Stop()` |
| D | Dash | `AfterimageDashTrigger.Dash(0.35 s)` (cambia temporalmente al preset SpeedDash) |
| C | Clear | `Clear()` |
| ↑ / ↓ | slider Speed | Velocidad del personaje (0–14 m/s). El trigger de velocidad arranca a 6 m/s y para a 4.5 m/s (histéresis) |
| Q / E | slider Intensity | `SetIntensity()` |
| 1–4 | botones de preset | `SetProfile()` con ClassicFighter / CyberHologram / ShadowNinja / SpeedDash |
| V | Compare presets | Muestra una fila de 4 maniquíes, cada uno con un preset y la estela siempre activa |
| H | Help | Muestra u oculta el panel explicativo |

El teclado funciona con el Input System nuevo y con el Input Manager clásico. Los botones IMGUI funcionan con los dos.

## Personaje: maniquí placeholder (licencia)

- **No se usa ningún modelo de terceros.** El maniquí se genera desde código (`_DevTools/Editor/DemoSceneBuilder.cs`, que no se distribuye). El resultado se guarda como assets propios en `Samples/Characters/PlaceholderMannequin/`: 3 mallas skinned en forma de tubo (torso, pierna, brazo) y 3 materiales URP/Lit.
- La cabeza es la esfera primitiva de Unity.
- El suelo es el plano primitivo de Unity.
- El nombre de los objetos de la escena indica que es un placeholder ("Hero", "Head (static mesh)").
- La animación es procedural (`DemoMannequinAnimator`): rota huesos según la velocidad del `DemoMover`. No hay clips ni Animator, así que la demo también muestra que el núcleo no depende del Animator.
- Un test (`Scene_ContainsNoThirdPartyModels`) comprueba que todas las mallas de la escena son primitivas de Unity o del maniquí generado.

## Cómo está configurado (lo que el comprador debe copiar)

Objeto **Hero**:

- `AfterimageController`:
  - Target Renderer = Torso.
  - Additional Renderers = 2 piernas y 2 brazos (SkinnedMeshRenderer).
  - Static Renderers = Head (MeshRenderer).
  - Profile = ClassicFighter.
  - Play On Enable = off.

  Cada fantasma captura 6 piezas, que se mueven como una sola silueta.
- `SpeedAfterimageTrigger`: Measure Transform, start 6 / stop 4.5.
- `AfterimageDashTrigger`: Dash Profile = SpeedDash.
- `DemoMover` y `DemoMannequinAnimator`: son solo de la demo. No forman parte del producto.

Fila de comparación (**Compare Row**, inactiva al cargar): 4 maniquíes con el mismo rig. Cada uno tiene su preset y `playOnEnable = true`, así que basta con `SetActive(true)` para ver los 4 presets a la vez y a la misma velocidad.

**Demo UI**: `AfterimageDemoUI` solo usa la API pública: `Spawn`, `Play`, `Stop`, `Clear`, `SetIntensity`, `SetProfile`, `Dash` y `IsActive`. Es un ejemplo de integración desde código.

**Global Volume**: perfil `Samples/Settings/AfterimageFX_Demo_Volume.asset` con Bloom (threshold 0.95, intensity 0.8). La cámara tiene `renderPostProcessing` activado.

## Dependencias

- URP 17 (ya requerido por el paquete).
- El Input System es opcional (`AFTERIMAGE_FX_INPUT_SYSTEM` mediante versionDefines). Sin él se usa el Input Manager clásico.
- No hay dependencias externas ni de la Asset Store.
- El asmdef de Samples sigue referenciando solo `CaracolasGames.AfterimageFX` y `Unity.InputSystem` (esta última es opcional).

## Archivos

| Archivo | Responsabilidad |
|---|---|
| `Samples/Scripts/Demo/DemoMover.cs` | Movimiento ping-pong en X con la velocidad controlada desde la UI |
| `Samples/Scripts/Demo/DemoMannequinAnimator.cs` | Ciclo de carrera procedural (piernas, rodillas, brazos, codos, cadera) |
| `Samples/Scripts/Demo/AfterimageDemoUI.cs` | Panel IMGUI, atajos de teclado, cambio de preset, fila de comparación |
| `Samples/Scenes/AfterimageFX_Demo.unity` | Escena generada |
| `Samples/Characters/PlaceholderMannequin/*` | Mallas y materiales del maniquí |
| `Samples/Settings/*` | Perfil del Volume (Bloom) y material del suelo |
| `_DevTools/Editor/DemoSceneBuilder.cs` | Generador (dev, no se distribuye). Lo llama `DevSetup.CreateDevAssets` y está en el menú *Tools/Afterimage FX Dev/Create Demo Scene* |
| `Tests/Editor/AfterimageDemoSceneTests.cs` | 6 tests de integridad: scripts perdidos, referencias rotas, cableado de controladores y UI, Bloom, sin modelos de terceros |
| `Tests/PlayMode/AfterimageDemoScenePlayTests.cs` | 5 tests de humo: spawn de 6 piezas, trigger de velocidad, dash con restauración del perfil, cambio de preset, comparación con 4 controladores activos |

Cambio colateral: en `AfterimageGhostUnlit.shader`, `_DepthPrepass` pasa de `[Toggle]` a `[ToggleUI]`. `[Toggle]` añadía la keyword no declarada `_DEPTHPREPASS_ON` al material ShadowNinja (aparecía como "invalid keyword"). El comportamiento no cambia, porque la propiedad solo controla `ZWrite`.

## Resultados verificados

- DevSetup en batch genera la escena sin errores.
- EditMode: 173/173.
- PlayMode: 73/73.

## Limitaciones

- **No verificado visualmente**: ni la escena, ni el aspecto de los presets, ni el Bloom se han mirado en pantalla (los tests corren con `-nographics`). Hace falta abrir la escena y revisarla.
- El maniquí es deliberadamente simple (tubos). Sirve para demostrar el efecto, no como material de marketing. Para capturas de la Asset Store conviene un personaje con licencia clara.
- La UI es IMGUI: es funcional y no depende de uGUI ni de TextMeshPro, pero visualmente es básica.
- La cámara es fija. En pantallas muy anchas o muy estrechas los extremos del recorrido (±7 m) pueden quedar justos.

## Riesgos

- Si el proyecto del comprador desactiva el post-procesado en el URP Renderer, los presets con glow se verán más apagados. El panel de ayuda de la demo no lo menciona todavía; queda para la documentación de compradores (Fase 17).
- Las etiquetas de la fila de comparación se colocan con `WorldToScreenPoint`. Con otra cámara o resolución pueden solaparse.
- Al regenerar la escena con DevSetup se sobrescribe cualquier edición manual de `AfterimageFX_Demo.unity`.
