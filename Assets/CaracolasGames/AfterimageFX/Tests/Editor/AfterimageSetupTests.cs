using System.Collections.Generic;
using System.Text;
using CaracolasGames.AfterimageFX.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimageSetupTests
    {
        private TestRig _body;
        private TestRig _cape;
        private GameObject _animatorChild;
        private MeshRenderer _helmet;
        private Mesh _mesh;
        private AfterimageProfile _profile;
        private readonly List<GameObject> _extra = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _body = TestRig.Create("Character");
            _cape = TestRig.Create("Cape");
            _cape.Root.transform.SetParent(_body.Root.transform, false);

            _animatorChild = new GameObject("Model");
            _animatorChild.transform.SetParent(_body.Root.transform, false);
            _animatorChild.AddComponent<Animator>();

            _mesh = new Mesh();
            _mesh.SetVertices(new List<Vector3> { Vector3.zero, Vector3.up, Vector3.right });
            _mesh.SetTriangles(new[] { 0, 1, 2 }, 0);
            var helmetGo = new GameObject("Helmet");
            helmetGo.transform.SetParent(_body.Bone1, false);
            helmetGo.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _helmet = helmetGo.AddComponent<MeshRenderer>();

            _profile = ScriptableObject.CreateInstance<AfterimageProfile>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _extra)
            {
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }

            _extra.Clear();
            _cape.Destroy();
            _body.Destroy();
            Object.DestroyImmediate(_mesh);
            Object.DestroyImmediate(_profile);
        }

        private AfterimageSetupOptions FullOptions()
        {
            var o = new AfterimageSetupOptions
            {
                Root = _body.Root,
                Profile = _profile,
                PlayOnEnable = true,
                AddSpeedTrigger = true,
                SpeedSource = SpeedAfterimageTrigger.SpeedSource.External,
                AddDashTrigger = true,
                AddAnimationEventBridge = true,
                BridgeObject = _animatorChild,
            };
            o.SkinnedRenderers.Add(_body.Renderer);
            o.SkinnedRenderers.Add(_cape.Renderer);
            o.StaticRenderers.Add(_helmet);
            return o;
        }

        private static string HierarchySnapshot(Transform root)
        {
            var sb = new StringBuilder();
            Append(root, 0, sb);
            return sb.ToString();
        }

        private static void Append(Transform t, int depth, StringBuilder sb)
        {
            sb.Append(depth).Append(':').Append(t.name).Append(':').Append(t.localPosition).Append('\n');
            for (int i = 0; i < t.childCount; i++)
            {
                Append(t.GetChild(i), depth + 1, sb);
            }
        }

        // ---- Apply ----------------------------------------------------------------

        [Test]
        public void Apply_AddsAndConfiguresEverything()
        {
            AfterimageController c = AfterimageSetup.Apply(FullOptions());

            Assert.IsNotNull(c);
            Assert.AreSame(_body.Renderer, c.TargetRenderer, "first skinned renderer is the target");
            CollectionAssert.AreEqual(new[] { _cape.Renderer }, c.AdditionalRenderers);
            CollectionAssert.AreEqual(new[] { _helmet }, c.StaticRenderers);
            Assert.AreSame(_profile, c.Profile);
            Assert.IsTrue(new SerializedObject(c).FindProperty("playOnEnable").boolValue);

            var speed = _body.Root.GetComponent<SpeedAfterimageTrigger>();
            Assert.IsNotNull(speed);
            Assert.AreSame(c, speed.Controller);
            Assert.AreEqual(SpeedAfterimageTrigger.SpeedSource.External, speed.Source);

            var dash = _body.Root.GetComponent<AfterimageDashTrigger>();
            Assert.AreSame(c, dash.Controller);

            var bridge = _animatorChild.GetComponent<AfterimageAnimationEventBridge>();
            Assert.IsNotNull(bridge, "bridge goes on the Animator's GameObject");
            Assert.AreSame(c, bridge.Controller);
            Assert.AreSame(dash, bridge.DashTrigger);
        }

        [Test]
        public void Apply_IsOneUndoStep()
        {
            AfterimageSetup.Apply(FullOptions());
            Undo.PerformUndo();

            Assert.IsNull(_body.Root.GetComponent<AfterimageController>());
            Assert.IsNull(_body.Root.GetComponent<SpeedAfterimageTrigger>());
            Assert.IsNull(_body.Root.GetComponent<AfterimageDashTrigger>());
            Assert.IsNull(_animatorChild.GetComponent<AfterimageAnimationEventBridge>());
        }

        [Test]
        public void Apply_Twice_ReusesComponents()
        {
            AfterimageController first = AfterimageSetup.Apply(FullOptions());
            AfterimageController second = AfterimageSetup.Apply(FullOptions());

            Assert.AreSame(first, second);
            Assert.AreEqual(1, _body.Root.GetComponents<AfterimageController>().Length);
            Assert.AreEqual(1, _body.Root.GetComponents<SpeedAfterimageTrigger>().Length);
            Assert.AreEqual(1, _body.Root.GetComponents<AfterimageDashTrigger>().Length);
            Assert.AreEqual(1, _animatorChild.GetComponents<AfterimageAnimationEventBridge>().Length);
        }

        [Test]
        public void Apply_IsNotDestructive()
        {
            string hierarchy = HierarchySnapshot(_body.Root.transform);
            string profileJson = EditorJsonUtility.ToJson(_profile);
            Vector3[] vertices = _mesh.vertices;
            Mesh skinnedSource = _body.Renderer.sharedMesh;

            AfterimageSetup.Apply(FullOptions());

            Assert.AreEqual(hierarchy, HierarchySnapshot(_body.Root.transform), "no GameObject created, moved or deleted");
            Assert.AreEqual(profileJson, EditorJsonUtility.ToJson(_profile), "profile asset untouched");
            CollectionAssert.AreEqual(vertices, _mesh.vertices, "static mesh untouched");
            Assert.AreSame(skinnedSource, _body.Renderer.sharedMesh);
            Assert.AreSame(_mesh, _helmet.GetComponent<MeshFilter>().sharedMesh);
        }

        [Test]
        public void Apply_NullAndDuplicateRenderers_AreDropped_ProfileKeptWhenNull()
        {
            AfterimageSetup.Apply(FullOptions());

            var o = new AfterimageSetupOptions { Root = _body.Root, Profile = null };
            o.SkinnedRenderers.AddRange(new[] { null, _cape.Renderer, _cape.Renderer, _body.Renderer });
            o.StaticRenderers.AddRange(new[] { _helmet, null, _helmet });
            AfterimageController c = AfterimageSetup.Apply(o);

            Assert.AreSame(_cape.Renderer, c.TargetRenderer);
            CollectionAssert.AreEqual(new[] { _body.Renderer }, c.AdditionalRenderers);
            CollectionAssert.AreEqual(new[] { _helmet }, c.StaticRenderers);
            Assert.AreSame(_profile, c.Profile, "a null profile option keeps the current one");
        }

        [Test]
        public void Apply_WithErrors_DoesNothing()
        {
            var o = new AfterimageSetupOptions { Root = _body.Root };
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Setup not applied"));
            Assert.IsNull(AfterimageSetup.Apply(o));
            Assert.IsNull(_body.Root.GetComponent<AfterimageController>());
        }

        // ---- Validate ---------------------------------------------------------------

        [Test]
        public void Validate_ReportsErrorsAndWarnings()
        {
            var errors = new List<string>();
            var warnings = new List<string>();

            Assert.IsFalse(AfterimageSetup.Validate(new AfterimageSetupOptions(), errors, warnings), "no root");
            Assert.IsFalse(AfterimageSetup.Validate(new AfterimageSetupOptions { Root = _body.Root }, errors, warnings), "no renderers");

            var outsider = TestRig.Create("Outsider");
            _extra.Add(outsider.Root);
            var o = new AfterimageSetupOptions { Root = _body.Root, AddAnimationEventBridge = true };
            o.SkinnedRenderers.Add(outsider.Renderer);
            Assert.IsTrue(AfterimageSetup.Validate(o, errors, warnings));
            Assert.That(warnings, Has.Some.Contains("No profile"));
            Assert.That(warnings, Has.Some.Contains("is not under"));
            Assert.That(warnings, Has.Some.Contains("no Animator"));
        }

        // ---- discovery helpers ----------------------------------------------------

        [Test]
        public void FindCandidates_FiltersFilterlessInactiveAndGhosts()
        {
            var noFilter = new GameObject("No Filter");
            noFilter.transform.SetParent(_body.Root.transform, false);
            noFilter.AddComponent<MeshRenderer>();

            _cape.Root.SetActive(false);

            AfterimageInstance ghost = AfterimageInstance.Create("Ghost Under Root");
            ghost.transform.SetParent(_body.Root.transform, false);

            var skinned = new List<SkinnedMeshRenderer>();
            var statics = new List<MeshRenderer>();
            AfterimageSetup.FindCandidates(_body.Root, false, skinned, statics);
            CollectionAssert.AreEqual(new[] { _body.Renderer }, skinned);
            CollectionAssert.AreEqual(new[] { _helmet }, statics, "no filterless renderer, no ghost piece");

            AfterimageSetup.FindCandidates(_body.Root, true, skinned, statics);
            CollectionAssert.AreEquivalent(new[] { _body.Renderer, _cape.Renderer }, skinned);

            Assert.AreSame(_animatorChild.GetComponent<Animator>(), AfterimageSetup.FindAnimator(_body.Root));
        }

        [Test]
        public void AppendUnique_AndRemoveNullEntries_EditSerializedLists()
        {
            var c = _body.Root.AddComponent<AfterimageController>();
            var so = new SerializedObject(c);
            SerializedProperty list = so.FindProperty("additionalRenderers");

            Assert.IsTrue(AfterimageSetup.AppendUnique(list, _cape.Renderer));
            Assert.IsFalse(AfterimageSetup.AppendUnique(list, _cape.Renderer));
            Assert.IsFalse(AfterimageSetup.AppendUnique(list, null));
            list.arraySize++; // Unity copies the last element into the new slot…
            list.GetArrayElementAtIndex(1).objectReferenceValue = null; // …so clear it explicitly (a "missing" entry)
            so.ApplyModifiedProperties();
            Assert.AreEqual(2, c.AdditionalRenderers.Count);

            Assert.AreEqual(1, AfterimageSetup.RemoveNullEntries(list));
            so.ApplyModifiedProperties();
            CollectionAssert.AreEqual(new[] { _cape.Renderer }, c.AdditionalRenderers);
        }

        [Test]
        public void CustomInspector_IsUsedForTheController()
        {
            var c = _body.Root.AddComponent<AfterimageController>();
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(c);
            try
            {
                Assert.AreEqual("AfterimageControllerEditor", editor.GetType().Name);
            }
            finally
            {
                Object.DestroyImmediate(editor);
            }
        }
    }
}
