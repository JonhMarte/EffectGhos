using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimageMultiRendererControllerTests
    {
        private TestRig _body;
        private TestRig _cape;
        private TestRig _hair;
        private Material _ghostMat;
        private AfterimageProfile _profile;
        private AfterimageController _controller;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _body = TestRig.Create("Body");
            _cape = TestRig.Create("Cape");
            _cape.Root.transform.SetParent(_body.Root.transform, false);
            _hair = TestRig.Create("Hair");
            _hair.Root.transform.SetParent(_body.Root.transform, false);

            _ghostMat = new Material(Shader.Find("Caracolas Games/Afterimage FX/Ghost Unlit"));
            _profile = TestProfiles.Create(_ghostMat, duration: 0.5f, spawnInterval: 0.05f, maxActiveGhosts: 5);

            _controller = _body.Root.AddComponent<AfterimageController>();
            _controller.TargetRenderer = _body.Renderer;
            _controller.SetAdditionalRenderers(new[] { _cape.Renderer, _hair.Renderer });
            _controller.SetProfile(_profile);
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            _hair.Destroy();
            _cape.Destroy();
            _body.Destroy();
            Object.DestroyImmediate(_profile);
            Object.DestroyImmediate(_ghostMat);
        }

        private static List<AfterimageInstance> VisibleGhosts()
        {
            var result = new List<AfterimageInstance>();
            foreach (AfterimageInstance g in Object.FindObjectsByType<AfterimageInstance>(FindObjectsSortMode.None))
            {
                if (g.IsVisible)
                {
                    result.Add(g);
                }
            }

            return result;
        }

        [Test]
        public void Spawn_CapturesEveryRenderer_IntoOneGhost()
        {
            Assert.IsTrue(_controller.Spawn());
            Assert.AreEqual(3, _controller.LastCapturedPieceCount);

            List<AfterimageInstance> ghosts = VisibleGhosts();
            Assert.AreEqual(1, ghosts.Count, "one logical instance");
            Assert.AreEqual(3, ghosts[0].VisiblePieceCount);
            Assert.AreEqual(1, _controller.ActiveGhostCount);
        }

        [Test]
        public void IgnoredRenderer_IsNotCaptured_EvenIfListed()
        {
            _controller.SetIgnored(_hair.Renderer, true);
            Assert.IsTrue(_controller.IsIgnored(_hair.Renderer));
            _controller.Spawn();
            Assert.AreEqual(2, _controller.LastCapturedPieceCount);
        }

        [UnityTest]
        public IEnumerator DisabledAndInactiveParts_AreSkipped_UntilBack()
        {
            _cape.Renderer.enabled = false;
            _hair.Root.SetActive(false);
            _controller.Spawn();
            Assert.AreEqual(1, _controller.LastCapturedPieceCount);

            yield return null; // one spawn per frame
            _cape.Renderer.enabled = true;
            _hair.Root.SetActive(true);
            _controller.Spawn();
            Assert.AreEqual(3, _controller.LastCapturedPieceCount);
        }

        [Test]
        public void EverythingExcluded_CaptureFails_WithNoSources()
        {
            _body.Renderer.enabled = false;
            _cape.Renderer.enabled = false;
            _hair.Renderer.enabled = false;

            Assert.IsFalse(_controller.Spawn());
            Assert.AreEqual(AfterimageSpawnResult.CaptureFailed, _controller.LastSpawnResult);
            Assert.AreEqual(CaptureStatus.NoSources, _controller.LastCaptureStatus);
            Assert.AreEqual(0, _controller.ActiveGhostCount);
        }

        [Test]
        public void SingleRenderer_KeepsDetailedFailureReason()
        {
            _controller.SetAdditionalRenderers(null);
            _body.Renderer.enabled = false;
            _controller.Spawn();
            Assert.AreEqual(CaptureStatus.RendererDisabled, _controller.LastCaptureStatus);
        }

        [Test]
        public void OnlyAdditionalRenderers_IsConfigured_AndSpawns()
        {
            _controller.TargetRenderer = null;
            Assert.IsTrue(_controller.IsConfigured);
            Assert.IsTrue(_controller.Spawn());
            Assert.AreEqual(2, _controller.LastCapturedPieceCount);
        }

        [Test]
        public void AddRenderer_FillsTargetFirst_AndRejectsDuplicates()
        {
            _controller.TargetRenderer = null;
            _controller.SetAdditionalRenderers(new SkinnedMeshRenderer[] { null, _cape.Renderer, _cape.Renderer });
            Assert.AreSame(_cape.Renderer, _controller.TargetRenderer, "first renderer added becomes the target");
            Assert.AreEqual(0, _controller.AdditionalRenderers.Count);

            Assert.IsTrue(_controller.AddRenderer(_hair.Renderer));
            Assert.IsFalse(_controller.AddRenderer(_hair.Renderer));
            Assert.IsFalse(_controller.AddRenderer(_cape.Renderer));
            Assert.IsFalse(_controller.AddRenderer(null));
            Assert.AreEqual(1, _controller.AdditionalRenderers.Count);

            Assert.IsTrue(_controller.RemoveRenderer(_hair.Renderer));
            Assert.AreEqual(0, _controller.AdditionalRenderers.Count);
        }

        [Test]
        public void FindUnassignedChildRenderers_ListsOnlyCandidates_AndAssignsNothing()
        {
            _controller.SetAdditionalRenderers(null);
            var accessory = TestRig.Create("Accessory");
            accessory.Root.transform.SetParent(_body.Root.transform, false);
            var hidden = TestRig.Create("Hidden");
            hidden.Root.transform.SetParent(_body.Root.transform, false);
            hidden.Root.SetActive(false);
            _controller.SetIgnored(_hair.Renderer, true);

            var found = new List<SkinnedMeshRenderer>();
            _controller.FindUnassignedChildRenderers(found);
            CollectionAssert.AreEquivalent(new[] { _cape.Renderer, accessory.Renderer }, found);
            Assert.AreEqual(0, _controller.AdditionalRenderers.Count, "discovery does not assign");

            _controller.FindUnassignedChildRenderers(found, includeInactive: true);
            CollectionAssert.AreEquivalent(new[] { _cape.Renderer, accessory.Renderer, hidden.Renderer }, found);

            hidden.Destroy();
            accessory.Destroy();
        }

        [UnityTest]
        public IEnumerator DestroyingController_ReleasesEveryPieceMesh()
        {
            _controller.Spawn();
            AfterimageInstance ghost = VisibleGhosts()[0];
            var meshes = new List<Mesh>();
            for (int i = 0; i < ghost.PieceCapacity; i++)
            {
                meshes.Add(ghost.GetPieceMesh(i));
            }

            Assert.AreEqual(3, meshes.Count);
            Object.Destroy(_controller);
            yield return null;
            yield return null;

            foreach (Mesh mesh in meshes)
            {
                Assert.IsTrue(mesh == null, "piece mesh released with the pool");
            }
        }

        [UnityTest]
        public IEnumerator ContinuousPlay_WithSeveralRenderers_StaysWithinLimit()
        {
            _controller.Play();
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                Assert.LessOrEqual(_controller.ActiveGhostCount, 5);
            }

            Assert.AreEqual(3, _controller.LastCapturedPieceCount);
        }
    }
}
