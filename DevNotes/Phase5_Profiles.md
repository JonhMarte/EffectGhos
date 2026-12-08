# Fase 5 – AfterimageProfile y presets

Documento interno de desarrollo (no es documentación del comprador).

## Clases y archivos

| Archivo | Responsabilidad |
|---|---|
| `Runtime/Profiles/AfterimageProfile.cs` | ScriptableObject (*Create > Caracolas Games > Afterimage FX > Profile*) con tiempo, aspecto, colocación y límites. Getters saneados, `ToFadeSettings()`, `ToPlacement()`, `GetValidationIssues(list)`. |
| `Runtime/Rendering/AfterimagePlacement.cs` | Offset (espacio World/Local) y escala uniforme respecto a la pose capturada. |
| `Runtime/Rendering/AfterimageInstance.cs` | `CaptureFrom(..., placement)` aplica offset y escala. |
| `Presets/AfterimageProfile_*.asset` | Los cuatro presets. |
| `Samples/Scripts/Diagnostics/CapturePreviewProbe.cs` | Ahora usa un perfil (intercambiable en Play). Sin perfil crea uno por defecto en runtime y lo destruye después. |
| `Samples/Scenes/Dev_Ghosts.unity` | Cuatro rigs, uno por preset, para compararlos. |

## Parámetros

| Grupo | Campo | Defecto | Rango aplicado | Coste |
|---|---|---|---|---|
| Timing | Spawn Interval | 0,08 s | ≥ 0,01 s | **Alto:** un BakeMesh por fantasma |
| | Duration | 0,4 s | ≥ 0 (0 = nunca se ven) | **Medio:** fantasmas vivos ≈ Duration / Interval |
| | Use Unscaled Time | no | – | Ninguno |
| Look | Material | ninguno | – | Shader más caro = más overdraw |
| | Color, Start/End Opacity, Fade Curve | cian, 0,6 → 0, lineal | opacidades 0..1 | Ninguno |
| Placement | Offset, Offset Space, Scale | 0, Local, 1 | escala ≥ 0,01 | Ninguno |
| Limits | Max Active Ghosts | 10 | 1..128 | **Alto:** una copia del mesh y un draw call por submesh por fantasma |

`EstimatedConcurrentGhosts` = ceil(Duration / Spawn Interval) ayuda a dimensionar el límite.

## Validación no destructiva

- `OnValidate` **no reescribe** ningún valor serializado: solo rellena `LastValidationIssues` (el inspector de la Fase 12 lo mostrará).
- Los getters devuelven valores saneados: limitan rangos, sustituyen NaN/infinito por el valor por defecto y tratan una curva vacía como lineal.
- Avisos: intervalo demasiado bajo, duración negativa o 0, material sin `_GhostColor`, opacidad siempre 0, curva vacía, escala ≤ 0, capacidad estimada mayor que el límite.
- Material vacío es válido: se conservan los materiales del personaje (sin fade si su shader no tiene `_GhostColor`). `Reset()` deja el material vacío porque el runtime no puede referenciar assets del paquete; el asistente de la Fase 12 asignará el material por defecto.

## Presets

Todos usan `AfterimageGhost_Default.mat`. El color se aplica por MaterialPropertyBlock, así que un material compartido basta para los cuatro.

| Preset | Intervalo | Duración | Opacidad | Color | Curva | Escala | Máx. | Vivos est. |
|---|---|---|---|---|---|---|---|---|
| Classic Fighter | 0,06 | 0,30 | 0,6 → 0 | blanco cálido | lineal | 1 | 6 | 5 |
| Cyber Hologram | 0,10 | 0,60 | 0,5 → 0 | cian | se mantiene y cae al final | 1,03 | 8 | 6 |
| Shadow Ninja | 0,05 | 0,40 | 0,8 → 0 | púrpura oscuro | ease-in (desaparece tarde) | 1 | 10 | 8 |
| Speed Dash | 0,03 | 0,25 | 0,5 → 0 | azul pálido | ease-out (cae pronto) | 1 | 10 | 9 |

Speed Dash es el más caro por spawns por segundo (≈33 BakeMesh/s mientras está activo).

## Prueba automática

Test Runner > EditMode > Run All: **79 tests** (nuevos: 15 de perfil y presets, 4 de colocación).

## Prueba manual

1. Abre `Samples/Scenes/Dev_Ghosts.unity` y pulsa Play: cuatro rigs con estelas distintas.
2. Selecciona un preset en `Presets/` y cambia sus valores durante Play: el rig que lo usa cambia sin recompilar.
3. Arrastra otro preset al campo *Profile* de una sonda durante Play: cambia el aspecto de los nuevos fantasmas.
4. Pon un valor inválido en un perfil (por ejemplo Duration negativa escribiéndolo en el YAML o vía debug inspector): el valor guardado no se modifica y el efecto usa el valor saneado.
5. Asigna un material URP Lit a un perfil: los fantasmas no se desvanecen (aviso en `LastValidationIssues`).
6. Con Offset (0, 0, -0,3) en Local, los fantasmas quedan detrás del rig según su orientación; con Scale 1,2 se ven más grandes respecto a su base.
