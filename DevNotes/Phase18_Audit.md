# Fase 18 – Auditoría final y preparación para la Unity Asset Store

Alcance: el paquete es la carpeta `Assets/CaracolasGames/AfterimageFX`. No se ha publicado nada ni se ha accedido a la cuenta de publisher. La subida y el envío los hace el publisher con Asset Store Publishing Tools.

## 1. Resultado de la auditoría

| Área | Resultado | Evidencia / acción |
|---|---|---|
| Estructura | **OK tras cambios** | Raíz única `CaracolasGames/AfterimageFX` con Runtime, Editor, Shaders, Materials, Presets, Samples, Tests y Documentation. Se ha sacado del paquete el contenido que solo servía para desarrollo (ver §2). |
| Namespaces | OK | Todo el código usa `CaracolasGames.AfterimageFX` y los subespacios `.Editor`, `.Samples` y `.Tests`. No hay clases en el namespace global. |
| Asmdefs | OK | Runtime (sin referencias), Editor (solo Editor), Samples, Tests.Shared, Tests.EditMode, Tests.Editor y Tests.PlayMode. Los tests están restringidos a `UNITY_INCLUDE_TESTS`. |
| Separación Runtime/Editor | OK | 0 usos de `UnityEditor` en `Runtime/` y `Samples/Scripts`. Fuera de `Editor/`, solo lo usan los tests: los asmdefs EditMode y Editor son solo para Editor, y el único test PlayMode que lo usa está protegido con `#if UNITY_EDITOR`. |
| Dependencias | OK | URP obligatoria. Input System opcional: los ejemplos funcionan con `#if` y el define `AFTERIMAGE_FX_INPUT_SYSTEM` viene de `versionDefines`. Sin dependencias de terceros. Que compile **sin** Input System instalado está sin verificar (M13). |
| Errores y warnings | OK (última ejecución completa) | 0 `warning CS` y 0 `error CS` del paquete en los logs de las fases 14–15. Sin APIs obsoletas (`FindObjectOfType` y similares). Tras los cambios de esta fase también: 0 `error CS` y 0 `warning CS` (C3). |
| Archivos temporales | OK | No hay `.tmp`, logs, `.csproj` ni `.sln` en el paquete. Todos los archivos y carpetas tienen `.meta`. No hay carpetas vacías. |
| Escenas demo | OK tras cambios | Solo `Samples/Scenes/AfterimageFX_Demo.unity`. `Dev_Ghosts` se ha movido a `_DevTools`. |
| Documentación | **Incompleta** | Hay README, CHANGELOG, Third-Party Notices y la guía PDF **en español**. **Falta la documentación en inglés para compradores (Fase 17).** |
| Licencias | OK | No hay assets de terceros. El maniquí, las mallas, los materiales y el shader son propios. Se ha creado `Third-Party Notices.txt`. |
| Nombres | OK | Prefijo `Afterimage`/`AfterimageFX` coherente. Los menús de usuario están en *Caracolas Games/Afterimage FX*. El componente de pruebas se ha movido a *Afterimage FX Dev* y fuera del paquete. |
| Referencias rotas | OK (automatizado) | Test `AfterimageDemoSceneTests` › Scene_HasNoMissingScripts y Scene_HasNoBrokenObjectReferences. Las presets apuntan a sus materiales (`AfterimageShaderTests`). |

## 2. Cambios de esta fase

- **Movidos fuera del paquete**, con `git mv` para conservar los GUID:
  - `Samples/Scenes/Dev_Ghosts.unity` → `_DevTools/Scenes/`
  - `Samples/Animations/Dev_DashEvents.{anim,controller}` → `_DevTools/Animations/`
  - `Samples/Materials/Placeholder_{Lower,Upper}.mat` → `_DevTools/Materials/`
  - `Samples/Scripts/Diagnostics/ProceduralSkinnedTestRig.cs` → `_DevTools/Runtime/`, con el asmdef nuevo `CaracolasGames.AfterimageFX.DevTools.Runtime`, el namespace `.DevTools` y el menú *Afterimage FX Dev*.
  - `Documentation/Dev/*.md` → `DevNotes/`, fuera de `Assets/`, para que no se importe.
- **Se quedan en el paquete** como ejemplos para compradores: `AfterimageKeyboardExample`, `AfterimageExternalSpeedExample` y `Diagnostics/AfterimageDebugOverlay`.
- **Archivos nuevos en el paquete:** `README.md`, `CHANGELOG.md` (1.0.0 – Unreleased) y `Third-Party Notices.txt`.
- **Herramienta de desarrollo nueva:** `_DevTools/Editor/PackageExporter.cs`, en el menú *Tools ▸ Afterimage FX Dev ▸ Export Test .unitypackage*. Exporta solo la carpeta del paquete a `Builds/AfterimageFX_1.0.0_test.unitypackage` para probar la importación en un proyecto limpio. **No es la subida a la Asset Store.**
- `DevSetup` ahora genera la escena y los assets de desarrollo en `_DevTools`.

## 3. Bloqueantes antes de enviar a revisión

1. **Documentación en inglés** (Fase 17).
2. **QA manual** de la matriz de la Fase 15 (M1–M16): como mínimo aspecto visual, proyecto limpio (M13) y Player build (M14).
3. **Mediciones de rendimiento en hardware real** con el benchmark de la Fase 16 (la auditoría, el arreglo del prewarm y los límites ya están hechos). No se pueden anunciar cifras sin medirlas.
4. **Revisión de código independiente** (Fase 19).
5. **Datos del publisher:** contacto de soporte en `README.md` (ahora es un marcador).
6. **Material de la ficha:** imágenes clave, capturas y vídeo, idealmente con un personaje con licencia clara.

## 4. Checklist de pruebas previo al envío

| # | Comprobación | Estado |
|---|---|---|
| C1 | EditMode completo en batch | **Aprobado** (173/173, 2026-12-08) |
| C2 | PlayMode completo en batch | **Aprobado** (80/80, 2026-12-08) |
| C3 | DevSetup regenera assets y escenas sin errores | **Aprobado** (0 `error CS` / 0 `warning CS` del proyecto) |
| C4 | Export de prueba `.unitypackage` | **Aprobado**: 312 KB, 109 entradas, todas bajo `Assets/CaracolasGames/AfterimageFX`, ninguna de `_DevTools` ni de `DevNotes` |
| C5 | Importar el `.unitypackage` en un proyecto URP limpio de Unity 6, sin errores de consola | Pendiente |
| C6 | Igual que C5, pero **sin** Input System (solo Input Manager) | Pendiente |
| C7 | Abrir la demo, probar todas las teclas y botones | Pendiente |
| C8 | Player build Windows Mono e IL2CPP con la demo | Pendiente |
| C9 | Build móvil (Android/iOS): shader y demo | Pendiente |
| C10 | Asset Store Validator (Publishing Tools) sin errores | Pendiente (lo ejecuta el publisher) |
| C11 | Matriz manual de la Fase 15 (M1–M16) | Pendiente |
| C12 | Revisión de la documentación en inglés frente a la API real | Pendiente (Fase 17) |

## 5. Claims de marketing

### Demostrados (por tests automáticos ejecutados)
- Captura la pose de personajes skinned y la congela mientras el personaje sigue animándose.
- Captura varios renderers (cuerpo, ropa, pelo, armas y props rígidos) en un único fantasma sincronizado.
- Funciona con cualquier sistema de movimiento: el núcleo no depende de Rigidbody, CharacterController, NavMeshAgent ni Animator, y la velocidad puede venir de un Transform o del código.
- Triggers manual, por velocidad (con histéresis), por dash y por Animation Events.
- Perfiles intercambiables en runtime sin recompilar, con 4 presets.
- Pool con límite estricto y política de saturación configurable. No crece sin límite (stress test de miles de spawns).
- Sin fugas de Mesh al destruir fantasmas, controladores o personajes, ni al descargar la escena (tests con instantánea de Mesh vivas).
- El fade no instancia materiales (MaterialPropertyBlock).
- Setup no destructivo, con un único Undo.
- Runtime sin dependencias de UnityEditor (revisión estática).
- Sin assets de terceros.

### Sin verificar (no anunciar todavía)
- Rendimiento, FPS o "ligero/optimizado para móvil": no medido (Fase 16).
- Compatibilidad con plataformas concretas (móvil, consolas, WebGL, VR): no probada.
- Builds IL2CPP / Mono: no probadas.
- Aspecto visual de los presets (glow, Fresnel, prepass): no inspeccionado en pantalla.
- Funcionamiento en un proyecto limpio y sin Input System: no probado.
- Compatibilidad con otras versiones de Unity distintas de 6000.2.12f1 o de URP distintas de 17.2.0.
- "Compatible con cualquier personaje": solo probado con rigs procedurales. No con Humanoid reales, Blend Shapes ni cloth.

## 6. Requisitos a verificar en las directrices oficiales vigentes de Unity

No los afirmo como hechos: deben comprobarse en las *Asset Store Submission Guidelines* y en la documentación del Publisher Portal en el momento del envío.

- Versión mínima de Unity aceptada para subir y cómo declarar la compatibilidad con URP (etiquetas y "Render pipeline compatibility").
- Formato y ubicación exigidos para la documentación (idioma, PDF/online, dentro del paquete o enlazada).
- Si se permiten o se recomiendan las carpetas de Tests en el paquete y cómo tratar asmdefs con `UNITY_INCLUDE_TESTS`.
- Cómo declarar dependencias de paquetes de Unity (URP obligatorio, Input System opcional).
- Requisitos de las imágenes clave, capturas y vídeo (tamaños, número, texto permitido).
- Tamaño máximo del paquete y tipos de archivo no permitidos.
- Reglas sobre la estructura de carpetas (una sola carpeta raíz bajo `Assets/`, nombre del publisher).
- EULA aplicable (Standard Unity Asset Store EULA) y si conviene o no incluir un archivo de licencia propio.
- Política sobre contenido de ejemplo con placeholders y sobre afirmaciones de rendimiento en la descripción.
- Requisitos de soporte (email o URL de contacto obligatorio).

## 7. Corrección durante la fase

`AfterimageExternalSpeedExample` (Samples) dependía del rig de pruebas `ProceduralSkinnedTestRig`. Al sacar el rig del paquete dejó de compilar, así que el ejemplo ahora lee la velocidad de `DemoMover`, que sí está en Samples. La escena de desarrollo usa en su lugar `_DevTools/Runtime/DevRigSpeedReporter`. Esta dependencia oculta solo apareció al separar el contenido: confirma que la separación era necesaria.
