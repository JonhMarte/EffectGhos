# Fase 9 – Dash y Animation Events

Documento interno de desarrollo (no es documentación del comprador).

## Clases y archivos

| Archivo | Responsabilidad |
|---|---|
| `Runtime/Triggers/AfterimageDashTrigger.cs` | Componente (*Add Component > Caracolas Games > Afterimage FX > Afterimage Dash Trigger*). `BeginDash()`, `EndDash()`, `Dash(segundos)`, evento `DashChanged`, perfil opcional solo durante el dash y límite de seguridad `MaxDashDuration`. |
| `Runtime/Triggers/AfterimageAnimationEventBridge.cs` | Componente (*… > Afterimage Animation Event Bridge*). Métodos públicos para Animation Events; spawn diferido a `LateUpdate`. |
| `Runtime/Core/AfterimageController.cs` | Nuevo: `SpawnCount` (fantasmas generados con éxito, cualquier origen). Lo usan los tests y el overlay; `Stats.Created` no sirve para contar spawns porque el prewarm ya crea los objetos. |
| `Samples/Scripts/AfterimageKeyboardExample.cs` | Nueva tecla **D**: `Dash(dashDuration)` si hay un Dash Trigger. |
| `Samples/Scripts/Diagnostics/AfterimageDebugOverlay.cs` | Muestra `spawned`. |
| `Samples/Animations/Dev_DashEvents.anim` + `.controller` | Clip de 2 s en bucle que anima `bendAngle` del rig de prueba y lleva eventos: 0,4 s BeginDash, 0,9 s EndDash, 1,5 s Spawn. Generado por DevSetup. |
| `Samples/Scenes/Dev_Ghosts.unity` | Rig de teclado con Dash Trigger (perfil SpeedDash durante el dash) y nuevo rig "Animation Events (Animator)" en (0, 0, -8). |
| `Tests/PlayMode/AfterimageDashAndEventTests.cs` | 19 tests de dash, puente y un `Animation` legacy real con evento. |

## Diseño

- **Sin suposiciones sobre el Animator Controller:** el puente no lee estados, parámetros, capas ni transiciones. Solo recibe llamadas por nombre de método (lo que hace Unity con cualquier Animation Event, tanto con `Animator` como con `Animation` legacy).
- **Spawn diferido:** los Animation Events se disparan durante la evaluación del Animator, antes de que la pose del frame sea definitiva para todo el personaje. `SpawnFromAnimationEvent()` solo marca la petición y el fantasma se captura en el `LateUpdate` del mismo frame.
- **Dash componible:** igual que el trigger de velocidad, llama a `controller.Spawn()` a su propio intervalo en lugar de `Play/Stop`. Puede funcionar solo, con el trigger de velocidad o con `Play` manual; el controller limita a un fantasma por frame.
- **Primer fantasma inmediato:** al empezar un dash el primer fantasma sale en el `LateUpdate` de ese mismo frame.
- **Dashes no se anidan:** `BeginDash` durante un dash solo reinicia los temporizadores; `DashChanged` no se vuelve a disparar.
- **Perfil de dash:** opcional. Al terminar se restaura el anterior (también el perfil por defecto), **salvo** que otro código haya cambiado el perfil del controller durante el dash; entonces no se toca.
- **Búsqueda automática:** el puente usa el controller asignado o el de este GameObject o un padre (el Animator suele estar en un hijo del personaje). El Dash Trigger se busca junto al controller.

## Protecciones

| Problema | Tratamiento |
|---|---|
| Una transición se salta el evento que termina el dash | `MaxDashDuration` (1 s por defecto) termina el dash. 0 = sin límite (no recomendado con eventos). |
| `Dash(0)`, negativo o NaN | Ignorado. |
| Se desactiva el trigger durante un dash | `OnDisable` termina el dash y restaura el perfil. |
| `BeginDash` con el componente desactivado | Ignorado. |
| Falta el controller o el Dash Trigger | Un único warning por componente; las llamadas siguientes no hacen nada. |
| `SetProfileFromAnimationEvent` con un objeto que no es `AfterimageProfile` | Warning; el perfil no cambia. |
| Varios orígenes piden spawn en el mismo frame | El controller genera uno (`AlreadySpawnedThisFrame`). |

## Ejemplos de integración

**1. Animation Events (cualquier Animator Controller)**

1. Añade `AfterimageController` al personaje (asigna el SkinnedMeshRenderer y un perfil).
2. Añade `AfterimageDashTrigger` al mismo GameObject (opcional: Dash Profile = SpeedDash).
3. Añade `AfterimageAnimationEventBridge` al GameObject que tiene el `Animator`.
4. En el clip (ventana Animation o pestaña *Events* del import del FBX) añade eventos con *Function*:
   - `SpawnFromAnimationEvent` – un fantasma.
   - `BeginDashFromAnimationEvent` / `EndDashFromAnimationEvent` – rastro mientras dura.
   - `DashFromAnimationEvent` con *Float* = segundos – dash con duración fija (no necesita evento de fin).
   - `PlayFromAnimationEvent` / `StopFromAnimationEvent`, `SetIntensityFromAnimationEvent` (*Float*), `SetProfileFromAnimationEvent` (*Object* = perfil).

**2. Desde tu código de movimiento**

```csharp
[SerializeField] AfterimageDashTrigger dashFx;

void StartDash() { /* tu lógica */ dashFx.BeginDash(); }
void FinishDash() { /* tu lógica */ dashFx.EndDash(); }
// o, si el dash dura un tiempo fijo:
void QuickDash() { dashFx.Dash(0.25f); }
```

**3. Orden externa de un solo fantasma** (golpe, hit-stop, parry…): `controller.Spawn()` desde cualquier script.

**4. Combinado con velocidad:** `SpeedAfterimageTrigger` + `AfterimageDashTrigger` en el mismo controller. Correr rápido deja rastro por velocidad; el dash fuerza rastro (con su perfil) aunque la velocidad no llegue al umbral.

## Cómo probar

Automático (batch): EditMode 114/114 y PlayMode 51/51 en verde (19 nuevos).

Manual (escena `Samples/Scenes/Dev_Ghosts.unity`, Play):

1. Rig de teclado (centro, z = -3): pulsa **D**. Durante 0,35 s debe salir un rastro denso con el perfil SpeedDash; después el overlay vuelve a mostrar ClassicFighter.
2. Rig "Animation Events" (z = -8): cada 2 s, al empezar el gran giro del tubo (0,4 s) aparece un rastro que se corta a los 0,9 s, y un único fantasma a los 1,5 s. El overlay debe mostrar el perfil SpeedDash solo durante el dash.
3. Abre `Dev_DashEvents.anim`, borra el evento de 0,9 s y pulsa Play: el dash debe terminar solo al cabo de 1 s (Max Dash Duration).
4. Rigs de velocidad: sin cambios respecto a la Fase 8.

## Limitaciones

- No se ha comprobado visualmente en GPU (los tests corren con `-nographics`). La escena no se ha probado a mano.
- El test de Animation Events usa el componente `Animation` legacy (se puede construir el clip en tiempo de ejecución). El camino con `Animator` solo está cubierto por el rig de la escena; la llamada a los métodos es la misma (SendMessage por nombre).
- Los eventos se pueden perder o repetir según las transiciones y el blending de Unity (por ejemplo, con dos clips mezclándose ambos disparan sus eventos). El puente no deduplica eventos; el controller sí deduplica spawns del mismo frame.
- `MaxDashDuration` y los temporizadores del dash usan `Time.time` (escalado). Con `timeScale = 0` el dash no avanza ni termina.
- El puente debe estar en el GameObject del Animator: Unity entrega los Animation Events solo a los componentes de ese GameObject.

## Riesgos

- Si dos clips con eventos de dash se mezclan, Begin y End pueden llegar desordenados. El límite de seguridad acota el daño a `MaxDashDuration`.
- Nombres de método en eventos: renombrarlos en el futuro rompería clips de los compradores. A partir de aquí se consideran API pública estable.
