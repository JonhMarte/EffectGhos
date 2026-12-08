# Fase 8 – Trigger de velocidad

Documento interno de desarrollo (no es documentación del comprador).

## Clases y archivos

| Archivo | Responsabilidad |
|---|---|
| `Runtime/Triggers/SpeedAfterimageTrigger.cs` | Componente (*Add Component > Caracolas Games > Afterimage FX > Speed Afterimage Trigger*). Decide cuándo generar fantasmas según la velocidad y llama a `controller.Spawn()`. |
| `Runtime/Triggers/AfterimageSpeedMeter.cs` | C# puro: convierte posiciones o velocidades externas en una velocidad suavizada; filtra deltaTime inválido y teletransportes. |
| `Runtime/Triggers/AfterimageSpeedGate.cs` | C# puro: encendido/apagado con histéresis y tiempo mínimo activo. |
| `Runtime/Core/AfterimageController.cs` | Nuevo: como máximo **un fantasma por frame** (`AlreadySpawnedThisFrame`). |
| `Samples/Scripts/AfterimageExternalSpeedExample.cs` | Ejemplo de puente: tu script de movimiento llama a `SetSpeed`. |
| `Samples/Scripts/Diagnostics/ProceduralSkinnedTestRig.cs` | Velocidad variable (`speedVariation`) y `CurrentSpeed`. |
| `Samples/Scenes/Dev_Ghosts.unity` | Dos rigs nuevos con velocidad 0–8 m/s: uno mide su Transform y otro recibe `SetSpeed`. |

## Diseño

- **Fuentes de velocidad:**
  - *Measure Transform* (por defecto): desplazamiento de un Transform entre frames (por defecto el propio).
  - *External*: valores de `SetSpeed(float)` o `SetVelocity(Vector3)` desde tu código.
- **Sin acoplamiento:** el trigger no referencia Rigidbody, CharacterController, NavMeshAgent ni Animator.
- **Componible:** el trigger llama a `Spawn()` a su propio intervalo, **no** a `Play()/Stop()`. Así puede combinarse con `Play` manual y con el dash/Animation Events de la Fase 9 sin que uno apague al otro. El controller descarta un segundo spawn en el mismo frame porque copiaría la misma pose.
- **Intervalo:** el del perfil (por defecto) o uno propio (*Custom Interval*, mínimo 0,01 s). El primer fantasma sale en el mismo frame en que se supera el umbral.
- **Orden:** mide y genera en `LateUpdate`, después de la animación y de la mayoría del código de movimiento.

## Protecciones

| Problema | Tratamiento |
|---|---|
| deltaTime 0, negativo, NaN o infinito (pausa, `timeScale = 0`) | La muestra se ignora y se conserva la posición de referencia; el movimiento se mide en el siguiente frame válido. |
| Teletransporte | Si la velocidad bruta supera *Max Plausible Speed* (100 m/s por defecto) la muestra se descarta, la nueva posición pasa a ser la referencia y la velocidad no cambia. Para teletransportes deliberados más lentos, llamar a `ResetMeasurement()`. |
| Oscilación cerca del umbral | Histéresis: enciende con *Start Speed* (6) y apaga por debajo de *Stop Speed* (4,5; siempre ≤ Start). Además, *Min Active Time* (0,15 s). |
| Ruido | Suavizado exponencial independiente del framerate (*Smoothing Time*, 0,08 s). |
| Velocidad externa que deja de llegar | Tras *External Timeout* (0,25 s) sin `SetSpeed` se considera 0. |
| Saltos y caídas | *Ignore Vertical* (activado por defecto) ignora el eje Y en la medición y en `SetVelocity`. |
| Valores NaN o infinitos | Se ignoran. |

## Independencia

- Desactivar el trigger: deja de generar, se reinicia la medición y lanza `ActiveChanged(false)` si estaba activo. El controller no se toca.
- Desactivar el controller: el trigger sigue midiendo; sus `Spawn()` devuelven `ControllerDisabled` sin efectos.

## Cómo conectar tu propio controlador de movimiento

1. Añade `SpeedAfterimageTrigger` junto al `AfterimageController` y pon *Source = External*.
2. En tu script, cada frame:
   ```csharp
   [SerializeField] SpeedAfterimageTrigger afterimageSpeed;
   void Update()
   {
       afterimageSpeed.SetSpeed(currentSpeed);               // tu valor
       // o: afterimageSpeed.SetVelocity(characterController.velocity);
       // o: afterimageSpeed.SetVelocity(rigidbody.linearVelocity);
       // o: afterimageSpeed.SetSpeed(agent.velocity.magnitude);
   }
   ```
3. Tras teletransportar al personaje: `afterimageSpeed.ResetMeasurement();`.

Si no quieres tocar tu código, deja *Source = Measure Transform*: funciona con cualquier sistema que mueva el Transform.

## API

```csharp
void SetSpeed(float worldUnitsPerSecond);
void SetVelocity(Vector3 velocity);
void ResetMeasurement();
event Action<bool> ActiveChanged;
bool IsActive { get; }
float CurrentSpeed { get; }
int RejectedTeleports { get; }
AfterimageController Controller { get; set; }
SpeedSource Source { get; set; }
Transform MeasuredTransform { get; set; }
```

## Pruebas automáticas

- **EditMode: 114 tests** (19 nuevos): medidor (deltaTime inválido, posición inválida, teletransporte, filtro desactivado, `SetReference`, vertical, suavizado y su independencia del framerate, NaN, reset) y compuerta (umbral, histéresis, tiempo mínimo, oscilación sin parpadeo, stop > start, valores inválidos).
- **PlayMode: 32 tests** (12 nuevos, con `Time.captureDeltaTime` fijo a 1/60): externo arriba/abajo del umbral, timeout, `SetVelocity` ignorando la vertical, medición de Transform, teletransporte, `ResetMeasurement`, pausa con `timeScale = 0`, trigger desactivado, desactivar estando activo, combinación con `Play` (máximo un fantasma por frame), controller desactivado, y el nuevo test de doble spawn en el mismo frame.

## Prueba manual

1. Abre `Samples/Scenes/Dev_Ghosts.unity` y pulsa Play.
2. Fila delantera, a los lados: dos rigs cuya velocidad oscila entre 0 y 8 m/s (preset Speed Dash). La etiqueta muestra la velocidad y `ON`/`off`.
   - Izquierda: *Measure Transform*. Derecha: *External* (alimentado por `AfterimageExternalSpeedExample`).
   - La estela aparece al pasar de 6 m/s y desaparece por debajo de 4,5 m/s, sin parpadeo.
3. En un rig de velocidad, cambia *Start/Stop Speed*, *Smoothing Time* y *Min Active Time* durante Play.
4. Arrastra el rig *Measure Transform* lejos en la vista Scene durante Play: no aparece estela (teletransporte) y `RejectedTeleports` aumenta.
5. Pausa el juego (`timeScale = 0` desde un script o el botón de pausa): no hay errores y el estado se mantiene.
6. Desactiva el trigger: la estela para; el rig de teclado y el controller siguen funcionando.
