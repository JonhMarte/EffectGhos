using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimageProfileTests
    {
        private const string PresetsFolder = "Assets/CaracolasGames/AfterimageFX/Presets";
        private AfterimageProfile _profile;
        private Material _ghostMat;

        [SetUp]
        public void SetUp()
        {
            _profile = ScriptableObject.CreateInstance<AfterimageProfile>();
            _ghostMat = new Material(Shader.Find("Caracolas Games/Afterimage FX/Ghost Unlit"));
            Set(so => so.FindProperty("material").objectReferenceValue = _ghostMat);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_profile);
            Object.DestroyImmediate(_ghostMat);
        }

        private void Set(System.Action<SerializedObject> edit)
        {
            var so = new SerializedObject(_profile);
            edit(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private float RawFloat(string name)
        {
            return new SerializedObject(_profile).FindProperty(name).floatValue;
        }

        private List<string> Issues()
        {
            var list = new List<string>();
            _profile.GetValidationIssues(list);
            return list;
        }

        // ---- defaults --------------------------------------------------------------

        [Test]
        public void Defaults_AreSafe_AndValid()
        {
            Assert.That(_profile.SpawnInterval, Is.GreaterThanOrEqualTo(AfterimageProfile.MinSpawnInterval));
            Assert.Greater(_profile.Duration, 0f);
            Assert.Greater(_profile.StartOpacity, 0f);
            Assert.AreEqual(1f, _profile.Scale);
            Assert.That(_profile.MaxActiveGhosts, Is.InRange(1, AfterimageProfile.MaxGhostsLimit));
            Assert.IsNotNull(_profile.FadeCurve);
            CollectionAssert.IsEmpty(Issues());
        }

        // ---- sanitizing without rewriting ------------------------------------------

        [Test]
        public void InvalidValues_AreSanitizedByGetters_ButNotRewritten()
        {
            Set(so =>
            {
                so.FindProperty("spawnInterval").floatValue = -1f;
                so.FindProperty("duration").floatValue = -5f;
                so.FindProperty("startOpacity").floatValue = 3f;
                so.FindProperty("scale").floatValue = 0f;
                so.FindProperty("maxActiveGhosts").intValue = 999;
            });

            Assert.AreEqual(AfterimageProfile.MinSpawnInterval, _profile.SpawnInterval);
            Assert.AreEqual(0f, _profile.Duration);
            Assert.AreEqual(1f, _profile.StartOpacity);
            Assert.AreEqual(0.01f, _profile.Scale);
            Assert.AreEqual(AfterimageProfile.MaxGhostsLimit, _profile.MaxActiveGhosts);

            // Serialized data untouched (non-destructive validation).
            Assert.AreEqual(-1f, RawFloat("spawnInterval"));
            Assert.AreEqual(-5f, RawFloat("duration"));
            Assert.AreEqual(0f, RawFloat("scale"));
        }

        [Test]
        public void NaN_FallsBackToDefaults()
        {
            Set(so =>
            {
                so.FindProperty("spawnInterval").floatValue = float.NaN;
                so.FindProperty("duration").floatValue = float.NaN;
                so.FindProperty("offset").vector3Value = new Vector3(float.NaN, 0f, 0f);
            });

            Assert.AreEqual(0.08f, _profile.SpawnInterval);
            Assert.AreEqual(0.4f, _profile.Duration);
            Assert.AreEqual(Vector3.zero, _profile.Offset);
        }

        [Test]
        public void EmptyCurve_IsTreatedAsLinear_AndReported()
        {
            Set(so => so.FindProperty("fadeCurve").animationCurveValue = new AnimationCurve());
            Assert.IsNull(_profile.FadeCurve);
            Assert.AreEqual(0.3f, _profile.ToFadeSettings().Evaluate(0.5f).a, 1e-4f);
            Assert.That(Issues(), Has.Some.Contains("Fade Curve"));
        }

        // ---- validation issues -----------------------------------------------------

        [Test]
        public void MaterialWithoutGhostColor_IsReported()
        {
            var lit = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            try
            {
                Set(so => so.FindProperty("material").objectReferenceValue = lit);
                Assert.That(Issues(), Has.Some.Contains("_GhostColor"));
            }
            finally
            {
                Object.DestroyImmediate(lit);
            }
        }

        [Test]
        public void NoMaterial_IsAllowed()
        {
            Set(so => so.FindProperty("material").objectReferenceValue = null);
            Assert.IsNull(_profile.Material);
            CollectionAssert.IsEmpty(Issues());
        }

        [Test]
        public void ZeroDuration_IsReported()
        {
            Set(so => so.FindProperty("duration").floatValue = 0f);
            Assert.That(Issues(), Has.Some.Contains("never be shown"));
        }

        [Test]
        public void InvisibleOpacity_IsReported()
        {
            Set(so =>
            {
                so.FindProperty("startOpacity").floatValue = 0f;
                so.FindProperty("endOpacity").floatValue = 0f;
            });
            Assert.That(Issues(), Has.Some.Contains("invisible"));
        }

        [Test]
        public void CapacityAboveLimit_IsReported()
        {
            Set(so =>
            {
                so.FindProperty("spawnInterval").floatValue = 0.02f;
                so.FindProperty("duration").floatValue = 1f;
                so.FindProperty("maxActiveGhosts").intValue = 10;
            });
            Assert.AreEqual(50, _profile.EstimatedConcurrentGhosts);
            Assert.That(Issues(), Has.Some.Contains("Max Active Ghosts"));
        }

        // ---- conversions -----------------------------------------------------------

        [Test]
        public void ToFadeSettings_MapsValues()
        {
            var curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            Set(so =>
            {
                so.FindProperty("duration").floatValue = 0.75f;
                so.FindProperty("startOpacity").floatValue = 0.9f;
                so.FindProperty("endOpacity").floatValue = 0.1f;
                so.FindProperty("color").colorValue = Color.red;
                so.FindProperty("fadeCurve").animationCurveValue = curve;
                so.FindProperty("useUnscaledTime").boolValue = true;
            });

            AfterimageFadeSettings f = _profile.ToFadeSettings();
            Assert.AreEqual(0.75f, f.Duration);
            Assert.AreEqual(0.9f, f.StartOpacity, 1e-5f);
            Assert.AreEqual(0.1f, f.EndOpacity, 1e-5f);
            Assert.AreEqual(Color.red, f.Color);
            Assert.IsTrue(f.UseUnscaledTime);
            Assert.AreSame(_profile.FadeCurve, f.FadeCurve, "curve is shared, not copied");
        }

        [Test]
        public void ToPlacement_MapsValues()
        {
            Set(so =>
            {
                so.FindProperty("offset").vector3Value = new Vector3(0f, 0.1f, -0.2f);
                so.FindProperty("offsetSpace").enumValueIndex = (int)AfterimageOffsetSpace.World;
                so.FindProperty("scale").floatValue = 1.2f;
            });

            AfterimagePlacement p = _profile.ToPlacement();
            Assert.AreEqual(new Vector3(0f, 0.1f, -0.2f), p.Offset);
            Assert.AreEqual(AfterimageOffsetSpace.World, p.OffsetSpace);
            Assert.AreEqual(1.2f, p.Scale, 1e-5f);
        }

        // ---- shipped presets -------------------------------------------------------

        [TestCase("ClassicFighter")]
        [TestCase("CyberHologram")]
        [TestCase("ShadowNinja")]
        [TestCase("SpeedDash")]
        public void Preset_Exists_IsValid_AndFades(string presetName)
        {
            string path = $"{PresetsFolder}/AfterimageProfile_{presetName}.asset";
            var preset = AssetDatabase.LoadAssetAtPath<AfterimageProfile>(path);
            Assert.IsNotNull(preset, $"missing preset {path}");

            var issues = new List<string>();
            Assert.IsTrue(preset.GetValidationIssues(issues), string.Join("\n", issues));
            Assert.IsTrue(AfterimageShaderProperties.SupportsFade(preset.Material), "preset material must fade");
        }
    }
}
