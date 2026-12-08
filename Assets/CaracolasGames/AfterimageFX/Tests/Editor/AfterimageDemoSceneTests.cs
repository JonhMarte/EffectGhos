using System.Collections.Generic;
using CaracolasGames.AfterimageFX.Samples;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CaracolasGames.AfterimageFX.Tests
{
    /// <summary>Static integrity of the shipped buyer demo scene (no missing scripts or broken references).</summary>
    public sealed class AfterimageDemoSceneTests
    {
        public const string DemoScenePath = "Assets/CaracolasGames/AfterimageFX/Samples/Scenes/AfterimageFX_Demo.unity";

        private Scene _scene;

        [OneTimeSetUp]
        public void Open()
        {
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(DemoScenePath), Is.Not.Null, "Demo scene missing: " + DemoScenePath);
            _scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Additive);
        }

        [OneTimeTearDown]
        public void Close()
        {
            if (_scene.IsValid())
            {
                EditorSceneManager.CloseScene(_scene, true);
            }
        }

        private IEnumerable<T> All<T>() where T : Component
        {
            foreach (GameObject root in _scene.GetRootGameObjects())
            {
                foreach (T c in root.GetComponentsInChildren<T>(true))
                {
                    yield return c;
                }
            }
        }

        [Test]
        public void Scene_HasNoMissingScripts()
        {
            int missing = 0;
            foreach (Transform t in All<Transform>())
            {
                missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            }

            Assert.That(missing, Is.Zero);
        }

        [Test]
        public void Scene_HasNoBrokenObjectReferences()
        {
            var broken = new List<string>();
            foreach (Component c in All<Component>())
            {
                var so = new SerializedObject(c);
                SerializedProperty p = so.GetIterator();
                while (p.Next(true))
                {
                    if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue == null && p.objectReferenceInstanceIDValue != 0)
                    {
                        broken.Add($"{c.gameObject.name}/{c.GetType().Name}.{p.propertyPath}");
                    }
                }
            }

            Assert.That(broken, Is.Empty);
        }

        [Test]
        public void EveryController_IsFullyWired()
        {
            var controllers = new List<AfterimageController>(All<AfterimageController>());
            Assert.That(controllers.Count, Is.EqualTo(5), "Hero + 4 compare mannequins");
            foreach (AfterimageController c in controllers)
            {
                var so = new SerializedObject(c);
                Assert.That(so.FindProperty("profile").objectReferenceValue, Is.Not.Null, c.name);
                var target = (SkinnedMeshRenderer)so.FindProperty("targetRenderer").objectReferenceValue;
                Assert.That(target, Is.Not.Null, c.name);
                Assert.That(target.sharedMesh, Is.Not.Null, c.name);
                Assert.That(c.AdditionalRenderers.Count, Is.EqualTo(4), c.name);
                foreach (SkinnedMeshRenderer r in c.AdditionalRenderers)
                {
                    Assert.That(r != null && r.sharedMesh != null && r.sharedMesh.bindposes.Length == r.bones.Length, c.name);
                }

                Assert.That(c.StaticRenderers.Count, Is.EqualTo(1), c.name);
                Assert.That(c.Profile.Material, Is.Not.Null, c.name);
            }
        }

        [Test]
        public void DemoUI_ReferencesEveryPresetAndCompareController()
        {
            var ui = new List<AfterimageDemoUI>(All<AfterimageDemoUI>());
            Assert.That(ui.Count, Is.EqualTo(1));
            var so = new SerializedObject(ui[0]);
            foreach (string field in new[] { "hero", "heroSpeedTrigger", "heroDash", "heroMover", "compareRoot" })
            {
                Assert.That(so.FindProperty(field).objectReferenceValue, Is.Not.Null, field);
            }

            foreach (string list in new[] { "presets", "compareMovers", "compareControllers" })
            {
                SerializedProperty p = so.FindProperty(list);
                Assert.That(p.arraySize, Is.EqualTo(4), list);
                for (int i = 0; i < p.arraySize; i++)
                {
                    Assert.That(p.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null, $"{list}[{i}]");
                }
            }

            Assert.That(so.FindProperty("presetNotes").arraySize, Is.EqualTo(4));
            Assert.That(((GameObject)so.FindProperty("compareRoot").objectReferenceValue).activeSelf, Is.False, "compare row starts hidden");
        }

        [Test]
        public void Scene_HasBloomVolumeAndPostProcessingCamera()
        {
            var volumes = new List<Volume>(All<Volume>());
            Assert.That(volumes.Count, Is.EqualTo(1));
            Assert.That(volumes[0].sharedProfile, Is.Not.Null);
            Assert.That(volumes[0].sharedProfile.Has<UnityEngine.Rendering.Universal.Bloom>(), Is.True);
            var cams = new List<Camera>(All<Camera>());
            Assert.That(cams.Count, Is.EqualTo(1));
        }

        [Test]
        public void Scene_ContainsNoThirdPartyModels()
        {
            // Every mesh used by the demo is either a Unity built-in primitive or the generated placeholder mannequin.
            foreach (Renderer r in All<Renderer>())
            {
                Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>().sharedMesh;
                string path = AssetDatabase.GetAssetPath(mesh);
                Assert.That(path == "Library/unity default resources" || path.StartsWith("Assets/CaracolasGames/AfterimageFX/Samples/Characters/PlaceholderMannequin/"),
                    $"{r.name}: {path}");
            }
        }
    }
}
