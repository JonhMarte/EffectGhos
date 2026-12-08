# Fase 3 – Representación de la silueta

Documento interno de desarrollo (no es documentación del comprador).

## Clases y archivos

| Archivo | Responsabilidad |
|---|---|
| `Runtime/Rendering/AfterimageInstance.cs` | Una silueta: GameObject raíz + hijo `Ghost Piece` con `MeshFilter` y `MeshRenderer`. Posee un único Mesh (creado en Awake, destruido en OnDestroy). `CaptureFrom(source, overrideMaterial, options)` hornea y muestra la pose. `Hide()` deja de dibujarla sin liberar nada. |
| `Materials/AfterimageGhost_URPUnlit_Provisional.mat` | Material provisional URP Unlit transparente. Se sustituirá por el shader propio en la Fase 13. |
| `Samples/Scripts/Diagnostics/CapturePreviewProbe.cs` | Sonda de desarrollo: genera siluetas periódicas con `AfterimageInstance` y destruye las más antiguas. |
| `Samples/Scripts/Diagnostics/ProceduralSkinnedTestRig.cs` | PLACEHOLDER: tubo skinned procedural con cadena de huesos animada y dos submeshes. Evita depender de modelos con licencia. |
| `Samples/Scenes/Dev_Phase3_Representation.unity` | Escena de prueba con dos rigs: A con material override y B con sus materiales originales. |
| `Assets/_DevTools/Editor/DevSetup.cs` | Generador de los assets de prueba (fuera del paquete). Menú *Tools > Afterimage FX Dev*. |

## Decisiones

- **No se duplica el personaje.** La silueta solo contiene el mesh horneado: sin Animator, huesos ni SkinnedMeshRenderer.
- **Propiedad:** destruir el GameObject de la silueta (directamente o al descargar la escena) libera su Mesh. `[ExecuteAlways]` garantiza que OnDestroy también corre en Edit Mode. Crear la instancia bajo un padre inactivo impediría Awake/OnDestroy: por eso se crea siempre con `AfterimageInstance.Create`.
- **Edit Mode:** las siluetas creadas fuera de Play llevan `HideFlags.DontSave` para no guardarse en la escena. En Play no se marcan, así que se destruyen al cambiar de escena.
- **Pose:** posición y rotación en mundo; la escala compensa una raíz escalada en ejes alineados. Lo recomendable es que la raíz no tenga escala.
- **Renderer:** sin sombras (proyectadas ni recibidas), sin light/reflection probes, `ForceNoMotion` (no ensucia motion blur/TAA), sin occlusion culling dinámico. Capa copiada del renderer original.
- **Materiales y submeshes:**
  - *Override* (recomendado): el mismo material compartido en cada submesh (`subMeshCount` entradas). Nunca se instancia un material.
  - *Sin override*: se copian los `sharedMaterials` del original tal cual, mismo orden. Si el original tiene menos materiales que submeshes, los submeshes sobrantes no se dibujan; si tiene más, Unity redibuja el último submesh con los extra (comportamiento estándar de Unity). El fade de la Fase 4 solo funcionará si esos shaders exponen la propiedad de opacidad.
  - Asignación con `GetSharedMaterials`/`SetSharedMaterials(List)` reutilizando una lista: sin arrays nuevos por captura.

## Material URP Unlit transparente (provisional)

Configuración (la misma que escribe el inspector de URP):

| Propiedad | Valor |
|---|---|
| Shader | `Universal Render Pipeline/Unlit` |
| Surface Type (`_Surface`) | 1 = Transparent (keyword `_SURFACE_TYPE_TRANSPARENT`) |
| Blending Mode (`_Blend`) | 0 = Alpha → `SrcAlpha / OneMinusSrcAlpha` |
| ZWrite (`_ZWrite`) | 0 (Off) |
| Render Face (`_Cull`) | Back |
| Render Queue | 3000 (Transparent), tag `RenderType=Transparent` |
| Base Color (`_BaseColor`) | (0.35, 0.85, 1, 0.45) |

**Propiedad que usará el fade:** con URP Unlit la opacidad es el canal alfa de `_BaseColor`. El shader propio de la Fase 13 expondrá una propiedad dedicada (prevista: `_GhostColor` + `_GhostAlpha`) para que el fade por MaterialPropertyBlock no pise el color base.

**Limitaciones conocidas:** con ZWrite Off, las caras de la misma silueta pueden dibujarse en orden incorrecto (se ve el interior). Entre siluetas, Unity ordena por distancia del objeto a la cámara, no por triángulo. Ambas cosas se abordan en la Fase 13 (opción de prepass de profundidad).

## Prueba automática

Test Runner > EditMode > Run All (38 tests: 23 de captura + 15 de instancia).

## Prueba manual

1. Abre `Assets/CaracolasGames/AfterimageFX/Samples/Scenes/Dev_Phase3_Representation.unity`.
2. Pulsa Play. Los dos tubos recorren un círculo doblándose.
3. Comprueba:
   - Cada 0,25 s aparece una silueta; se mantienen 6.
   - Rig A: siluetas azules translúcidas en ambos submeshes.
   - Rig B: siluetas con los colores originales (rojo abajo, amarillo arriba).
   - Las siluetas mantienen la pose aunque el tubo siga moviéndose.
   - En la jerarquía, cada `Capture Preview N` solo tiene un hijo `Ghost Piece` (MeshFilter + MeshRenderer), sin Animator ni huesos.
   - Sal de Play: no quedan objetos `Capture Preview` en la jerarquía.
4. Opcional: en un rig, cambia *Override Material* o la escala del GameObject durante Play.

> **Actualización Fase 4:** el material provisional URP Unlit y la escena `Dev_Phase3_Representation` se han sustituido por `Materials/AfterimageGhost_Default.mat` (shader propio `Ghost Unlit`) y `Samples/Scenes/Dev_Ghosts.unity`. Ver `Phase4_FadeLifecycle.md`.
