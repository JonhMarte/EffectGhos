using CaracolasGames.AfterimageFX.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimageShaderTests
    {
        private const string ShaderName = "Caracolas Games/Afterimage FX/Ghost Unlit";
        private const string Materials = "Assets/CaracolasGames/AfterimageFX/Materials";
        private const string Presets = "Assets/CaracolasGames/AfterimageFX/Presets";

        private static Shader GhostShader => Shader.Find(ShaderName);

        [Test]
        public void Shader_ImportsWithoutErrors()
        {
            Shader shader = GhostShader;
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), "shader has compile/import errors");
            foreach (ShaderMessage m in ShaderUtil.GetShaderMessages(shader))
            {
                Assert.AreNotEqual(UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error, m.severity, m.message);
            }
        }

        [Test]
        public void Shader_HasPrepassThenForwardPass()
        {
            Shader shader = GhostShader;
            Assert.AreEqual(2, shader.passCount);
            // Unity reports LightMode values upper-cased (e.g. "SRPDEFAULTUNLIT"); pass matching is case-insensitive.
            Assert.That(shader.FindPassTagValue(0, new ShaderTagId("LightMode")).name, Is.EqualTo("SRPDefaultUnlit").IgnoreCase);
            Assert.That(shader.FindPassTagValue(1, new ShaderTagId("LightMode")).name, Is.EqualTo("UniversalForward").IgnoreCase);
            Assert.AreEqual((int)RenderQueue.Transparent, shader.renderQueue);
        }

        [TestCase("_GhostColor")]
        [TestCase("_GlowIntensity")]
        [TestCase("_Fresnel")]
        [TestCase("_RimColor")]
        [TestCase("_RimPower")]
        [TestCase("_CoreOpacity")]
        [TestCase("_SrcBlend")]
        [TestCase("_DstBlend")]
        [TestCase("_ZTest")]
        [TestCase("_Cull")]
        [TestCase("_DepthPrepass")]
        public void Shader_DeclaresProperty(string property)
        {
            Assert.GreaterOrEqual(GhostShader.FindPropertyIndex(property), 0, property);
        }

        [Test]
        public void NewMaterial_DefaultsAreSafe()
        {
            var mat = new Material(GhostShader);
            try
            {
                AfterimageGhostShaderGUI.SyncPrepass(mat);
                Assert.IsFalse(mat.GetShaderPassEnabled(AfterimageGhostShaderGUI.PrepassLightMode), "prepass off by default");
                Assert.AreEqual(0f, mat.GetFloat("_DepthPrepass"), "prepass ZWrite follows this value: Off");
                Assert.AreEqual(AfterimageGhostShaderGUI.GhostBlendMode.Alpha, AfterimageGhostShaderGUI.GetBlendMode(mat));
                Assert.AreEqual((float)CompareFunction.LessEqual, mat.GetFloat("_ZTest"));
                Assert.AreEqual((float)CullMode.Back, mat.GetFloat("_Cull"));
                Assert.IsTrue(AfterimageShaderProperties.SupportsFade(mat));
            }
            finally
            {
                Object.DestroyImmediate(mat);
            }
        }

        [Test]
        public void BlendModeAndPrepass_Helpers_RoundTrip()
        {
            var mat = new Material(GhostShader);
            try
            {
                AfterimageGhostShaderGUI.SetBlendMode(mat, AfterimageGhostShaderGUI.GhostBlendMode.Additive);
                Assert.AreEqual(AfterimageGhostShaderGUI.GhostBlendMode.Additive, AfterimageGhostShaderGUI.GetBlendMode(mat));
                Assert.AreEqual((float)BlendMode.SrcAlpha, mat.GetFloat("_SrcBlend"));
                Assert.AreEqual((float)BlendMode.One, mat.GetFloat("_DstBlend"));

                AfterimageGhostShaderGUI.SetBlendMode(mat, AfterimageGhostShaderGUI.GhostBlendMode.Alpha);
                Assert.AreEqual((float)BlendMode.OneMinusSrcAlpha, mat.GetFloat("_DstBlend"));

                mat.SetFloat("_DepthPrepass", 1f);
                AfterimageGhostShaderGUI.SyncPrepass(mat);
                Assert.IsTrue(mat.GetShaderPassEnabled(AfterimageGhostShaderGUI.PrepassLightMode));
                mat.SetFloat("_DepthPrepass", 0f);
                AfterimageGhostShaderGUI.SyncPrepass(mat);
                Assert.IsFalse(mat.GetShaderPassEnabled(AfterimageGhostShaderGUI.PrepassLightMode));
            }
            finally
            {
                Object.DestroyImmediate(mat);
            }
        }

        [TestCase("ClassicFighter", AfterimageGhostShaderGUI.GhostBlendMode.Alpha, false, false)]
        [TestCase("CyberHologram", AfterimageGhostShaderGUI.GhostBlendMode.Additive, true, false)]
        [TestCase("ShadowNinja", AfterimageGhostShaderGUI.GhostBlendMode.Alpha, false, true)]
        [TestCase("SpeedDash", AfterimageGhostShaderGUI.GhostBlendMode.Additive, true, false)]
        public void PresetMaterial_IsConfigured_AndUsedByItsPreset(string preset,
            AfterimageGhostShaderGUI.GhostBlendMode blend, bool fresnel, bool prepass)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{Materials}/AfterimageGhost_{preset}.mat");
            Assert.IsNotNull(mat, "material asset");
            Assert.AreSame(GhostShader, mat.shader);
            Assert.AreEqual(blend, AfterimageGhostShaderGUI.GetBlendMode(mat));
            Assert.AreEqual(fresnel, mat.IsKeywordEnabled("_FRESNEL_ON"), "keyword");
            Assert.AreEqual(fresnel ? 1f : 0f, mat.GetFloat("_Fresnel"), "toggle matches keyword");
            Assert.AreEqual(prepass, mat.GetShaderPassEnabled(AfterimageGhostShaderGUI.PrepassLightMode), "prepass pass");
            Assert.AreEqual(prepass ? 1f : 0f, mat.GetFloat("_DepthPrepass"), "prepass toggle");
            Assert.GreaterOrEqual(mat.renderQueue, (int)RenderQueue.Transparent);

            var profile = AssetDatabase.LoadAssetAtPath<AfterimageProfile>($"{Presets}/AfterimageProfile_{preset}.asset");
            Assert.AreSame(mat, profile.Material, "preset uses its own material");
        }

        [Test]
        public void DefaultMaterial_IsPlainAlpha_WithoutPrepass()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{Materials}/AfterimageGhost_Default.mat");
            Assert.IsNotNull(mat);
            Assert.AreEqual(AfterimageGhostShaderGUI.GhostBlendMode.Alpha, AfterimageGhostShaderGUI.GetBlendMode(mat));
            Assert.IsFalse(mat.IsKeywordEnabled("_FRESNEL_ON"));
            Assert.IsFalse(mat.GetShaderPassEnabled(AfterimageGhostShaderGUI.PrepassLightMode));
        }
    }
}
