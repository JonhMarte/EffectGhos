using NUnit.Framework;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimageFadeTests
    {
        private const string GhostShaderName = "Caracolas Games/Afterimage FX/Ghost Unlit";
        private const float Eps = 1e-4f;

        private TestRig _rig;
        private AfterimageInstance _ghost;
        private Material _ghostMat;
        private MaterialPropertyBlock _readBlock;

        [SetUp]
        public void SetUp()
        {
            _rig = TestRig.Create();
            Shader shader = Shader.Find(GhostShaderName);
            Assert.IsNotNull(shader, "included ghost shader not found");
            _ghostMat = new Material(shader) { name = "Ghost" };
            _ghostMat.SetColor(AfterimageShaderProperties.GhostColor, Color.magenta);
            _ghost = AfterimageInstance.Create("Fade Ghost");
            _readBlock = new MaterialPropertyBlock();
        }

        [TearDown]
        public void TearDown()
        {
            if (_ghost != null)
            {
                Object.DestroyImmediate(_ghost.gameObject);
            }

            _rig.Destroy();
            Object.DestroyImmediate(_ghostMat);
        }

        private Color BlockColor()
        {
            _ghost.Renderer.GetPropertyBlock(_readBlock);
            return _readBlock.GetColor(AfterimageShaderProperties.GhostColor);
        }

        private static AfterimageFadeSettings Fade(float duration, float start = 0.8f, float end = 0f, AnimationCurve curve = null)
        {
            return new AfterimageFadeSettings(duration, start, end, new Color(1f, 0.5f, 0.25f, 1f), curve);
        }

        // ---- settings --------------------------------------------------------------

        [Test]
        public void Settings_AreClamped()
        {
            var s = new AfterimageFadeSettings(-2f, 1.5f, -0.5f, Color.white);
            Assert.AreEqual(0f, s.Duration);
            Assert.AreEqual(1f, s.StartOpacity);
            Assert.AreEqual(0f, s.EndOpacity);

            Assert.AreEqual(0f, new AfterimageFadeSettings(float.NaN, 1f, 0f, Color.white).Duration);
        }

        [Test]
        public void Evaluate_LinearByDefault_AndScaledByColorAlpha()
        {
            var s = new AfterimageFadeSettings(1f, 1f, 0f, new Color(1f, 1f, 1f, 0.5f));
            Assert.AreEqual(0.5f, s.Evaluate(0f).a, Eps);
            Assert.AreEqual(0.25f, s.Evaluate(0.5f).a, Eps);
            Assert.AreEqual(0f, s.Evaluate(1f).a, Eps);
            Assert.AreEqual(0.5f, s.Evaluate(-3f).a, Eps, "age is clamped");
        }

        [Test]
        public void Evaluate_UsesCurve()
        {
            // Holds the start opacity until half life, then drops.
            var curve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 0f), new Keyframe(1f, 1f));
            var s = new AfterimageFadeSettings(1f, 1f, 0f, Color.white, curve);
            Assert.AreEqual(1f, s.Evaluate(0.25f).a, 0.01f);
            Assert.Less(s.Evaluate(0.9f).a, 0.5f);
        }

        [Test]
        public void Evaluate_CanFadeIn()
        {
            var s = new AfterimageFadeSettings(1f, 0f, 1f, Color.white);
            Assert.AreEqual(0f, s.Evaluate(0f).a, Eps);
            Assert.AreEqual(1f, s.Evaluate(1f).a, Eps);
        }

        // ---- instance fade ---------------------------------------------------------

        [Test]
        public void Begin_WithoutCapture_ReturnsFalse()
        {
            Assert.IsFalse(_ghost.Begin(Fade(1f), 0f));
            Assert.IsFalse(_ghost.IsPlaying);
        }

        [Test]
        public void Begin_ZeroDuration_HidesAndReturnsFalse()
        {
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            Assert.IsFalse(_ghost.Begin(Fade(0f), 0f));
            Assert.IsFalse(_ghost.IsVisible);
            Assert.IsFalse(_ghost.IsPlaying);
        }

        [Test]
        public void Begin_WritesStartColorThroughPropertyBlock()
        {
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            Assert.IsTrue(_ghost.Begin(Fade(1f), 10f));
            Assert.IsTrue(_ghost.IsPlaying);

            Color c = BlockColor();
            Assert.AreEqual(0.8f, c.a, Eps);
            Assert.AreEqual(0.5f, c.g, Eps);
        }

        [Test]
        public void Tick_FadesOverTime_ThenHides()
        {
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            _ghost.Begin(Fade(2f), 10f);

            Assert.IsTrue(_ghost.Tick(11f));
            Assert.AreEqual(0.4f, BlockColor().a, Eps);
            Assert.AreEqual(0.4f, _ghost.CurrentColor.a, Eps);

            Assert.IsFalse(_ghost.Tick(12f));
            Assert.IsFalse(_ghost.IsVisible);
            Assert.IsFalse(_ghost.IsPlaying);
            Assert.IsFalse(_ghost.Tick(13f), "ticking a finished ghost stays false");
        }

        [Test]
        public void Tick_BeforeStartTime_HoldsStartColor()
        {
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            _ghost.Begin(Fade(1f), 10f);
            Assert.IsTrue(_ghost.Tick(9f));
            Assert.AreEqual(0.8f, BlockColor().a, Eps);
        }

        [Test]
        public void Fade_NeverInstancesOrModifiesTheMaterial()
        {
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            _ghost.Begin(Fade(1f), 0f);
            _ghost.Tick(0.5f);

            Assert.AreSame(_ghostMat, _ghost.Renderer.sharedMaterial);
            Assert.AreEqual(Color.magenta, _ghostMat.GetColor(AfterimageShaderProperties.GhostColor));
        }

        [Test]
        public void Hide_ClearsPropertyBlock()
        {
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            _ghost.Begin(Fade(1f), 0f);
            _ghost.Hide();

            Assert.IsFalse(_ghost.Renderer.HasPropertyBlock());
            Assert.IsFalse(_ghost.IsPlaying);
        }

        [Test]
        public void IncludedShader_SupportsFade_UrpLitDoesNot()
        {
            Assert.IsTrue(AfterimageShaderProperties.SupportsFade(_ghostMat));
            var lit = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            try
            {
                Assert.IsFalse(AfterimageShaderProperties.SupportsFade(lit));
            }
            finally
            {
                Object.DestroyImmediate(lit);
            }
        }

        [Test]
        public void ReusedGhost_RestartsCleanly()
        {
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            _ghost.Begin(Fade(1f), 0f);
            Assert.IsFalse(_ghost.Tick(5f));

            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            Assert.IsTrue(_ghost.Begin(Fade(1f), 5f));
            Assert.IsTrue(_ghost.IsVisible);
            Assert.AreEqual(0.8f, BlockColor().a, Eps);
        }
    }
}
