# Fase 13 – Shader y materiales URP

Documento interno de desarrollo (no es documentación del comprador).

**Compatibilidad declarada: solo URP** (probado en el proyecto con URP 17.2 / Unity 6000.2). No se declara compatibilidad con HDRP ni con Built-in: el shader tiene `RenderPipeline = UniversalPipeline` y `Fallback Off`, así que en otro pipeline no se dibuja.

## Archivos

| Archivo | Responsabilidad |
|---|---|
| `Shaders/AfterimageGhostUnlit.shader` | "Caracolas Games/Afterimage FX/Ghost Unlit". Dos passes: prepass de profundidad opcional y pass de color. |
| `Editor/AfterimageGhostShaderGUI.cs` | Inspector del material. Muestra *Blend Mode* (Alpha/Additive) en lugar de los factores de blend, mantiene sincronizado el pass del prepass (`SetShaderPassEnabled`) y avisa si la cola es menor que 3000. Expone `GetBlendMode`, `SetBlendMode` y `SyncPrepass`. |
| `Materials/AfterimageGhost_{ClassicFighter,CyberHologram,ShadowNinja,SpeedDash}.mat` | Nuevos: un material por preset. Cada preset (`Presets/*.asset`) apunta a su material. |
| `Materials/AfterimageGhost_Default.mat` | Alpha simple, sin Fresnel ni prepass. Es el material para perfiles propios. |
| `Tests/Editor/AfterimageShaderTests.cs` | 20 casos (con TestCase): importación sin errores, passes, propiedades, valores por defecto seguros, helpers y configuración de los materiales. |

## Contrato del fade (sin cambios)

Afterimage FX escribe `_GhostColor` en cada fantasma mediante un MaterialPropertyBlock. RGB es el tinte; A es la opacidad final (alpha del color del perfil × fade × intensidad). Cualquier shader propio que declare una propiedad `Color` llamada `_GhostColor` y use su alfa como opacidad es compatible. El `_GhostColor` del material solo sirve para la vista previa.

## Propiedades

| Propiedad | Uso |
|---|---|
| `_GhostColor` (HDR) | Color y opacidad; lo escribe el sistema por fantasma. |
| `_GlowIntensity` (1–8) | Multiplica el RGB. Con HDR y Bloom produce brillo. No cambia la opacidad. |
| `_Fresnel` (toggle, keyword local `_FRESNEL_ON`) | Activa el borde Fresnel. |
| `_RimColor` (HDR), `_RimPower`, `_CoreOpacity` | Color del borde (se suma al color), anchura del borde y opacidad del interior respecto al borde. |
| `_SrcBlend` / `_DstBlend` | Alpha = SrcAlpha, OneMinusSrcAlpha. Additive = SrcAlpha, One. |
| `_ZTest` | Por defecto LEqual. *Always* hace que los fantasmas se vean a través de paredes. |
| `_Cull` | Por defecto Back. *Off* muestra las caras traseras (mallas abiertas). |
| `_DepthPrepass` | Prepass de profundidad (ver abajo). |

## Estado de render

| | Pass "GhostDepthPrepass" (`SRPDefaultUnlit`) | Pass "Ghost" (`UniversalForward`) |
|---|---|---|
| Blend | — (ColorMask 0) | `[_SrcBlend] [_DstBlend]` |
| ZWrite | `[_DepthPrepass]` (Off salvo que se active) | Off |
| ZTest | `[_ZTest]` | `[_ZTest]` |
| Cull | `[_Cull]` | `[_Cull]` |
| Activo | Solo si *Depth Prepass* está activado (el material inspector desactiva el pass si no) | Siempre |

- **Cola:** Transparent (3000). URP ordena los transparentes de atrás hacia delante **por objeto**, usando el centro de sus bounds.
- **No incluye:** sombras (no hay pass ShadowCaster), escritura en `_CameraDepthTexture` (no hay DepthOnly ni DepthNormals), iluminación ni niebla.
- **SRP Batcher:** el material es compatible, porque todas sus propiedades están en `UnityPerMaterial`. Pero cada fantasma lleva un MaterialPropertyBlock, y los renderers con property block se dibujan fuera del SRP Batcher. En la práctica, **cada pieza de cada fantasma es un draw call**.

## Prepass de profundidad

URP dibuja, para cada objeto, el pass `SRPDefaultUnlit` antes que `UniversalForward`. Con el prepass activado, cada pieza escribe primero su profundidad y después solo se colorea su superficie más cercana. Así se obtiene una silueta sólida y uniforme, sin que se vean las caras interiores (brazo detrás del torso, por ejemplo). Lo usa el material ShadowNinja.

**Doble seguridad:** el ZWrite del prepass depende de `_DepthPrepass`. Un material creado por código (`new Material(shader)`, con todos los passes activos) no escribe profundidad aunque el pass se ejecute; solo cuesta un draw. El inspector y `SyncPrepass` desactivan además el pass cuando la opción está apagada.

**Coste y efectos secundarios:**

- Añade un draw call por pieza.
- Escribe profundidad dentro de la cola de transparentes, así que los transparentes que se dibujen después y estén detrás del fantasma (partículas, otros fantasmas más lejanos que se dibujen más tarde) quedan ocultos por él.
- Las piezas **distintas** de un mismo fantasma siguen siendo objetos separados y pueden solaparse entre sí.

## Los cuatro materiales de preset

| Preset | Blend | Fresnel | Prepass | Glow | Idea |
|---|---|---|---|---|---|
| ClassicFighter | Alpha | No | No | 1 | Rastro cálido y legible |
| CyberHologram | Additive | Sí (borde cian, power 2.5, interior 0.25) | No | 1.5 | Holograma con bordes brillantes |
| ShadowNinja | Alpha | No | **Sí** | 1 | Siluetas oscuras y sólidas |
| SpeedDash | Additive | Sí (suave, power 1.5, interior 0.5) | No | 1.2 | Estela clara de velocidad |

Estos materiales los genera `DevSetup.CreateDevAssets` (herramienta interna, fuera del paquete). Los `.mat` resultantes sí forman parte del paquete.

## Orden de transparencia: limitaciones

- Los fantasmas se ordenan por objeto (por el centro de los bounds), no por píxel. Cuando dos fantasmas, o un fantasma y otro transparente, se cruzan, el orden puede ser incorrecto en algunas zonas. Es inherente a los transparentes en URP.
- Sin prepass, en un fantasma Alpha se ven las caras interiores del mismo objeto (más opacidad donde se superponen). El prepass lo corrige por pieza.
- Additive no depende del orden (la suma es conmutativa), pero sobre fondos claros apenas se ve y sobre fondos blancos es invisible.
- Con ZTest Always los fantasmas se ven a través de todo, también a través del propio personaje.

## Cómo probar

Automático:

- EditMode 167/167 y PlayMode 68/68 en verde (batch), con 20 casos nuevos en `Tests/Editor/AfterimageShaderTests.cs`.
- `ShaderUtil.ShaderHasError` comprueba la importación y el análisis del shader. Con `-nographics` no se garantiza la compilación para cada GPU.
- Detalle verificado: Unity devuelve los valores de `LightMode` en mayúsculas (`SRPDEFAULTUNLIT`) y así los guarda en `disabledShaderPasses`. La comparación de passes no distingue mayúsculas.

Manual (escena `Dev_Ghosts`, Play):

1. Fila de atrás: comprueba que cada preset tiene su aspecto:
   - ClassicFighter: Alpha cálido.
   - CyberHologram: cian aditivo con bordes brillantes.
   - ShadowNinja: oscuro y sólido, sin caras interiores visibles.
   - SpeedDash: claro y aditivo.
2. ShadowNinja: desactiva *Depth Prepass* en su material. Deben verse las zonas interiores más opacas donde el tubo se dobla sobre sí mismo.
3. CyberHologram: sube *Rim Power* (el borde se estrecha) y baja *Core Opacity* a 0 (solo queda el borde).
4. Pon *Glow Intensity* a 4 con Bloom en un Volume: los fantasmas deben brillar.
5. Pon ZTest en Always y coloca un cubo delante: los fantasmas deben verse a través de él.
6. Crea un material nuevo con el shader: *Depth Prepass* desactivado, Blend Alpha y el aviso de cola si la cambias a 2000.
7. En el Frame Debugger: con prepass, 2 draws por pieza; sin prepass, 1.

## Limitaciones

- No se ha comprobado visualmente en GPU.
- El Fresnel necesita normales en la malla. Las mallas sin normales dan un borde incorrecto (rim máximo en toda la superficie).
- No hay soporte de VR/XR verificado: el shader incluye las macros de stereo, pero no se ha probado.
- No hay modo "Premultiplied" ni dithering para transparencia ordenada.
- El brillo (glow) depende del Bloom del proyecto; el shader solo produce valores HDR.

## Riesgos

- El truco de `SRPDefaultUnlit` + `UniversalForward` depende del orden de passes de URP para cada objeto. Es un comportamiento conocido y estable de URP, pero no está en un contrato documentado de la API. Si una versión futura lo cambia, el prepass dejaría de ocultar las caras interiores (sin romper nada más).
- `GetBlendMode` interpreta cualquier `_DstBlend` distinto de One como Alpha. Si un usuario edita los factores por debug, el inspector mostraría Alpha.
