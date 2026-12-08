using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CaracolasGames.AfterimageFX.Editor
{
    /// <summary>
    /// Material inspector for "Caracolas Games/Afterimage FX/Ghost Unlit": groups the options, offers a
    /// Blend Mode (Alpha / Additive) instead of raw blend factors, and keeps the depth prepass pass enabled
    /// only when the Depth Prepass option is on.
    /// </summary>
    public sealed class AfterimageGhostShaderGUI : ShaderGUI
    {
        /// <summary>Blend presets offered by the inspector.</summary>
        public enum GhostBlendMode
        {
            /// <summary>SrcAlpha, OneMinusSrcAlpha: ghosts cover what is behind them.</summary>
            Alpha = 0,

            /// <summary>SrcAlpha, One: ghosts add light (holograms, energy trails). Invisible on white.</summary>
            Additive = 1,
        }

        /// <summary>LightMode of the optional depth prepass.</summary>
        public const string PrepassLightMode = "SRPDefaultUnlit";

        private static readonly GUIContent BlendLabel = new GUIContent("Blend Mode", "Alpha: normal transparency. Additive: adds light (good for holograms and dashes; invisible over white).");

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] props)
        {
            Material material = (Material)editor.target;

            EditorGUILayout.LabelField("Ghost", EditorStyles.boldLabel);
            Draw(editor, props, "_GhostColor");
            EditorGUILayout.HelpBox("At runtime Afterimage FX overrides Ghost Color per ghost (profile Color, fade and intensity). The value here is only a preview.", MessageType.None);
            Draw(editor, props, "_GlowIntensity");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Fresnel Rim", EditorStyles.boldLabel);
            MaterialProperty fresnel = FindProperty("_Fresnel", props);
            editor.ShaderProperty(fresnel, fresnel.displayName);
            using (new EditorGUI.DisabledScope(fresnel.floatValue < 0.5f && !fresnel.hasMixedValue))
            {
                Draw(editor, props, "_RimColor");
                Draw(editor, props, "_RimPower");
                Draw(editor, props, "_CoreOpacity");
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Rendering", EditorStyles.boldLabel);
            MaterialProperty src = FindProperty("_SrcBlend", props);
            MaterialProperty dst = FindProperty("_DstBlend", props);
            EditorGUI.showMixedValue = src.hasMixedValue || dst.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            var mode = (GhostBlendMode)EditorGUILayout.EnumPopup(BlendLabel, GetBlendMode(material));
            if (EditorGUI.EndChangeCheck())
            {
                editor.RegisterPropertyChangeUndo("Blend Mode");
                foreach (Object o in editor.targets)
                {
                    SetBlendMode((Material)o, mode);
                }
            }

            EditorGUI.showMixedValue = false;

            Draw(editor, props, "_ZTest");
            Draw(editor, props, "_Cull");

            MaterialProperty prepass = FindProperty("_DepthPrepass", props);
            EditorGUI.BeginChangeCheck();
            editor.ShaderProperty(prepass, new GUIContent("Depth Prepass", "Draws only the front-most surface of each ghost piece: solid silhouettes without inner faces. Costs one extra draw per piece and can hide transparent objects drawn after it."));
            if (EditorGUI.EndChangeCheck())
            {
                foreach (Object o in editor.targets)
                {
                    SyncPrepass((Material)o);
                }
            }

            EditorGUILayout.Space();
            editor.RenderQueueField();
            if (material.renderQueue < (int)RenderQueue.Transparent)
            {
                EditorGUILayout.HelpBox("Ghosts are transparent: a queue below 3000 draws them before other transparents and breaks back-to-front sorting.", MessageType.Warning);
            }
        }

        public override void ValidateMaterial(Material material)
        {
            SyncPrepass(material);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            SyncPrepass(material);
        }

        /// <summary>Current blend preset (factors that match neither preset read as Alpha).</summary>
        public static GhostBlendMode GetBlendMode(Material material)
        {
            return material.HasProperty("_DstBlend") && (int)material.GetFloat("_DstBlend") == (int)BlendMode.One
                ? GhostBlendMode.Additive
                : GhostBlendMode.Alpha;
        }

        /// <summary>Set the blend factors of <paramref name="material"/> for a preset.</summary>
        public static void SetBlendMode(Material material, GhostBlendMode mode)
        {
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", mode == GhostBlendMode.Additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            EditorUtility.SetDirty(material);
        }

        /// <summary>Enable the prepass pass only when the Depth Prepass option is on.</summary>
        public static void SyncPrepass(Material material)
        {
            if (material == null || !material.HasProperty("_DepthPrepass"))
            {
                return;
            }

            bool on = material.GetFloat("_DepthPrepass") > 0.5f;
            if (material.GetShaderPassEnabled(PrepassLightMode) != on)
            {
                material.SetShaderPassEnabled(PrepassLightMode, on);
                EditorUtility.SetDirty(material);
            }
        }

        private static void Draw(MaterialEditor editor, MaterialProperty[] props, string name)
        {
            MaterialProperty p = FindProperty(name, props, false);
            if (p != null)
            {
                editor.ShaderProperty(p, p.displayName);
            }
        }
    }
}
