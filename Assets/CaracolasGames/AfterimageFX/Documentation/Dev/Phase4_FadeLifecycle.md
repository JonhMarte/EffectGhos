# Fase 4 – Fade y ciclo de vida

Documento interno de desarrollo (no es documentación del comprador).

## Clases y archivos

| Archivo | Responsabilidad |
|---|---|
| `Shaders/AfterimageGhostUnlit.shader` | Shader URP mínimo `Caracolas Games/Afterimage FX/Ghost Unlit`: transparente, unlit, color `_GhostColor`. Se ampliará en la Fase 13. |
| `Materials/AfterimageGhost_Default.mat` | Material por defecto con ese shader. Sustituye al provisional URP Unlit. |
| `Runtime/Rendering/AfterimageShaderProperties.cs` | Contrato de shader: nombre e ID de `_GhostColor`, `SupportsFade(material)`. |
| `Runtime/Rendering/AfterimageFadeSettings.cs` | Duración, opacidad inicial/final, color, curva y reloj (escalado o no). `Evaluate(t)` da el color con el alfa final. |
| `Runtime/Rendering/AfterimageInstance.cs` | Nuevo: `Begin(settings[, startTime])`, `Tick([now])`, `IsPlaying`, `CurrentColor`. `Hide()` ahora también termina el fade y limpia el property block. |
| `Runtime/Core/AfterimageActiveSet.cs` | Posee las siluetas que se están desvaneciendo; las avanza y entrega cada una exactamente una vez a un callback de liberación. |
| `Samples/Scripts/Diagnostics/CapturePreviewProbe.cs` | Sonda: ahora genera siluetas con fade usando el conjunto activo. Hace de controlador provisional hasta la Fase 7. |
| `Samples/Scenes/Dev_Ghosts.unity` | Escena de prueba (sustituye a `Dev_Phase3_Representation`). |

## Fórmula del fade

```
t       = (ahora - inicio) / duración            (limitado a 0..1)
mezcla  = curva(t)        (sin curva: lineal, = t)
opacidad = lerp(opacidadInicial, opacidadFinal, mezcla)
_GhostColor = (color.rgb, color.a * opacidad)
```

La curva va de 0 (opacidad inicial) a 1 (opacidad final). Se permite fade-in (inicial < final).

## MaterialPropertyBlock

- Cada frame se escribe `_GhostColor` en el renderer con `SetPropertyBlock`. Se usa **un único bloque estático compartido** (hilo principal): `SetPropertyBlock` copia los valores, así que no hay asignaciones por silueta ni materiales instanciados.
- El material compartido nunca se modifica (lo verifica un test).
- `Hide()` llama a `SetPropertyBlock(null)` para que una silueta reutilizada (pool, Fase 6) empiece limpia.
- **Coste:** los renderers con property block quedan fuera del SRP Batcher. Medir en la Fase 16.

## Compatibilidad con shaders externos

El fade solo funciona si el shader del material declara una propiedad **Color llamada `_GhostColor`** y usa su alfa como opacidad. Con otros shaders (por ejemplo URP Lit/Unlit, o los materiales originales del personaje cuando no hay override) la silueta se dibuja a opacidad fija y desaparece de golpe al acabar su vida. `AfterimageShaderProperties.SupportsFade(material)` permite detectarlo (el inspector de la Fase 12 lo usará para avisar).

## Ciclo de vida y propiedad

| Recurso | Lo crea | Lo posee | Lo destruye |
|---|---|---|---|
| Mesh de la silueta | `AfterimageInstance.Awake` | La instancia | `AfterimageInstance.OnDestroy` |
| GameObject de la silueta | `AfterimageInstance.Create` | El conjunto activo mientras vive; luego el callback de liberación | Callback por defecto: `SafeDestroy(gameObject)`. En la Fase 6 el pool lo recuperará en lugar de destruirlo. |
| Material | El usuario (asset) | El usuario | Nunca Afterimage FX |
| Property block | Estático compartido | Afterimage FX | No se destruye (objeto gestionado) |

Casos límite:

- **Duración 0:** `Begin` devuelve `false`, la silueta se oculta y `AfterimageActiveSet.Add` la libera inmediatamente. Nunca llega a verse.
- **Begin sin captura previa:** devuelve `false`.
- **Tick con tiempo anterior al inicio:** mantiene el color inicial.
- **Stop / desactivación del dueño:** el dueño llama a `ReleaseAll()` en `OnDisable`: todas las siluetas se ocultan y liberan.
- **Destrucción del dueño:** llama a `Dispose()` en `OnDestroy` (idempotente; después rechaza `Add`).
- **Silueta destruida desde fuera** (descarga de escena): se descarta sin llamar al callback.
- **Doble liberación:** imposible. `Add` ignora duplicados y `ReleaseAll` anula cada entrada antes de liberarla.
- **timeScale = 0:** con reloj escalado las siluetas se congelan; con `UseUnscaledTime` siguen desvaneciéndose.

La política de "Stop" del controlador (dejar que las siluetas terminen su fade o eliminarlas al instante) se decidirá en la Fase 7; ambas son posibles con esta API.

## Prueba automática

Test Runner > EditMode > Run All: **60 tests** (23 captura, 15 instancia, 13 fade, 9 conjunto activo).

## Prueba manual

1. Abre `Assets/CaracolasGames/AfterimageFX/Samples/Scenes/Dev_Ghosts.unity` y pulsa Play.
2. Rig A (material override): estela azul que se desvanece en 0,5 s.
3. Rig B (materiales originales URP Lit): las siluetas **no** se desvanecen y desaparecen de golpe. Es el comportamiento documentado para shaders sin `_GhostColor`.
4. En el Inspector de la sonda de Rig A, durante Play:
   - Cambia *Duration*, *Start/End Opacity*, *Color* y *Fade Curve*: el efecto cambia en las nuevas siluetas.
   - Pon *Duration* a 0: dejan de aparecer siluetas y no se acumulan objetos en la jerarquía.
   - Pon `Time.timeScale` a 0 (o pausa con *Use Unscaled Time* activado/desactivado) y comprueba la diferencia.
   - Desactiva el componente: todas sus siluetas desaparecen al instante.
   - Borra el GameObject del rig: no quedan objetos `Afterimage (probe)`.
5. Selecciona `AfterimageGhost_Default.mat`: su color no cambia durante Play (no se instancia ni se modifica).
