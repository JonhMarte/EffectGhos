using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimageStaticRendererControllerTests
    {
        private TestRig _body;
        private Mesh _mesh;
        private Material _ghostMat;
        private AfterimageProfile _profile;
        private AfterimageController _controller;
        private MeshRenderer _helmet;
        private MeshRenderer _sword;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _body = TestRig.Create("Body");
            _mesh = new Mesh { name = "Static Part Mesh" };
            _mesh.SetVertices(new List<Vector3> { Vector3.zero, Vector3.right, Vector3.up });
            _mesh.SetTriangles(new[] { 0, 1, 2 }, 0);

            _helmet = CreateStatic("Helmet", _body.Bone1);
            _sword = CreateStatic("Sword", _body.Bone0);

            _ghostMat = new Material(Shader.Find("Caracolas Games/Afterimage FX/Ghost Unlit"));
            _profile = TestProfiles.Create(_ghostMat, duration: 0.5f, spawnInterval: 0.05f, maxActiveGhosts: 5);

            _controller = _body.Root.AddComponent<AfterimageController>();
            _controller.TargetRenderer = _body.Renderer;
            _controller.SetStaticRenderers(new[] { _helmet, _sword });
            _controller.SetProfile(_profile);
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            _body.Destroy();
            Object.DestroyImmediate(_mesh);
            Object.DestroyImmediate(_profile);
            Object.DestroyImmediate(_ghostMat);
        }

        private MeshRenderer CreateStatic(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            return go.AddComponent<MeshRenderer>();
        }

        [Test]
        public void Spawn_SkinnedAndStaticParts_InOneGhost()
        {
            Assert.IsTrue(_controller.Spawn());
            Assert.AreEqual(3, _controller.LastCapturedPieceCount);
            Assert.AreEqual(1, _controller.ActiveGhostCount);
            Assert.AreSame(_mesh, _helmet.GetComponent<MeshFilter>().sharedMesh, "source untouched");
        }

        [Test]
        public void StaticPart_Ignored_OrInactive_IsSkipped()
        {
            _controller.SetIgnored(_helmet, true);
            Assert.IsTrue(_controller.IsIgnored(_helmet));
            _controller.Spawn();
            Assert.AreEqual(2, _controller.LastCapturedPieceCount);
        }

        [UnityTest]
        public IEnumerator InactiveStaticPart_IsSkipped_UntilActiveAgain()
        {
            _sword.gameObject.SetActive(false);
            _controller.Spawn();
            Assert.AreEqual(2, _controller.LastCapturedPieceCount);

            yield return null;
            _sword.gameObject.SetActive(true);
            _controller.Spawn();
            Assert.AreEqual(3, _controller.LastCapturedPieceCount);
        }

        [Test]
        public void OnlyStaticParts_IsConfigured_AndSpawns()
        {
            _controller.TargetRenderer = null;
            Assert.IsTrue(_controller.IsConfigured);
            Assert.IsTrue(_controller.Spawn());
            Assert.AreEqual(2, _controller.LastCapturedPieceCount);
        }

        [Test]
        public void AddStaticRenderer_RejectsNullAndDuplicates()
        {
            Assert.IsFalse(_controller.AddStaticRenderer(null));
            Assert.IsFalse(_controller.AddStaticRenderer(_helmet));
            Assert.IsTrue(_controller.RemoveStaticRenderer(_helmet));
            Assert.AreEqual(1, _controller.StaticRenderers.Count);
            _controller.SetStaticRenderers(new[] { _helmet, null, _helmet });
            Assert.AreEqual(1, _controller.StaticRenderers.Count);
        }

        [Test]
        public void FindUnassignedChildStaticRenderers_SkipsAssignedIgnoredAndFilterless()
        {
            _controller.SetStaticRenderers(null);
            _controller.SetIgnored(_sword, true);
            var noFilter = new GameObject("No Filter");
            noFilter.transform.SetParent(_body.Root.transform, false);
            noFilter.AddComponent<MeshRenderer>();

            var found = new List<MeshRenderer>();
            _controller.FindUnassignedChildStaticRenderers(found);
            CollectionAssert.AreEqual(new[] { _helmet }, found);
            Assert.AreEqual(0, _controller.StaticRenderers.Count, "discovery does not assign");
        }

        [UnityTest]
        public IEnumerator DestroyingController_KeepsStaticSourceMesh()
        {
            _controller.Spawn();
            Object.Destroy(_controller);
            yield return null;
            yield return null;
            Assert.IsTrue(_mesh != null, "static meshes belong to the user");
            Assert.AreEqual(3, _mesh.vertexCount);
        }
    }
}
