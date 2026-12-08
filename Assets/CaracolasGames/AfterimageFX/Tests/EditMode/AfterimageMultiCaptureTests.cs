using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimageMultiCaptureTests
    {
        private const float Tolerance = 1e-4f;

        private TestRig _body;
        private TestRig _cape;
        private TestRig _hair;
        private AfterimageInstance _ghost;
        private Material _bodyMat;
        private Material _capeMat;
        private Material _ghostMat;
        private List<SkinnedMeshRenderer> _sources;

        [SetUp]
        public void SetUp()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            _bodyMat = new Material(shader) { name = "Body" };
            _capeMat = new Material(shader) { name = "Cape" };
            _ghostMat = new Material(shader) { name = "Ghost" };

            _body = TestRig.Create("Body");
            _body.Renderer.sharedMaterials = new[] { _bodyMat, _bodyMat };
            _body.Root.transform.SetPositionAndRotation(new Vector3(1f, 0f, 2f), Quaternion.Euler(0f, 30f, 0f));
            _body.Bone1.localRotation = Quaternion.Euler(0f, 0f, 25f);

            // Parts are separate rigs parented to the body, like clothes or hair on a character.
            _cape = TestRig.Create("Cape");
            _cape.Renderer.sharedMaterials = new[] { _capeMat, _capeMat };
            _cape.Root.transform.SetParent(_body.Root.transform, false);
            _cape.Root.transform.SetLocalPositionAndRotation(new Vector3(0f, 0.2f, -0.4f), Quaternion.Euler(10f, 0f, 0f));
            _cape.Bone1.localRotation = Quaternion.Euler(0f, 0f, -15f);

            _hair = TestRig.Create("Hair");
            _hair.Root.transform.SetParent(_body.Root.transform, false);
            _hair.Root.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            _hair.Root.transform.localScale = new Vector3(0.5f, 0.3f, 0.5f);

            _sources = new List<SkinnedMeshRenderer> { _body.Renderer, _cape.Renderer, _hair.Renderer };
            _ghost = AfterimageInstance.Create("Multi Ghost");
        }

        [TearDown]
        public void TearDown()
        {
            if (_ghost != null)
            {
                Object.DestroyImmediate(_ghost.gameObject);
            }

            _hair.Destroy();
            _cape.Destroy();
            _body.Destroy();
            Object.DestroyImmediate(_bodyMat);
            Object.DestroyImmediate(_capeMat);
            Object.DestroyImmediate(_ghostMat);
        }

        private void AssertPieceMatches(int piece, TestRig rig, float scale = 1f, Vector3 pivot = default)
        {
            Matrix4x4 m = _ghost.GetPieceRenderer(piece).transform.localToWorldMatrix;
            Vector3[] baked = _ghost.GetPieceMesh(piece).vertices;
            Assert.AreEqual(rig.SourceMesh.vertexCount, baked.Length, $"piece {piece} vertex count");
            for (int i = 0; i < baked.Length; i++)
            {
                Vector3 expected = pivot + (rig.ExpectedWorldVertex(i) - pivot) * scale;
                Vector3 actual = m.MultiplyPoint3x4(baked[i]);
                Assert.That(Vector3.Distance(expected, actual), Is.LessThan(Tolerance),
                    $"piece {piece} vertex {i}: expected {expected:F5}, got {actual:F5}");
            }
        }

        [Test]
        public void ThreeRenderers_OneGhost_EveryPieceMatchesItsSkinning()
        {
            Assert.AreEqual(CaptureStatus.Success, _ghost.CaptureFrom(_sources, _ghostMat, out int pieces));
            Assert.AreEqual(3, pieces);
            Assert.AreEqual(3, _ghost.VisiblePieceCount);
            AssertPieceMatches(0, _body);
            AssertPieceMatches(1, _cape);
            AssertPieceMatches(2, _hair);
        }

        [Test]
        public void EveryPiece_OwnsItsMesh_AndIsChildOfTheGhost()
        {
            _ghost.CaptureFrom(_sources, _ghostMat, out _);
            var meshes = new HashSet<Mesh>();
            for (int i = 0; i < _ghost.PieceCapacity; i++)
            {
                Assert.IsTrue(meshes.Add(_ghost.GetPieceMesh(i)), "meshes are not shared between pieces");
                Assert.AreNotSame(_body.SourceMesh, _ghost.GetPieceMesh(i));
                Assert.AreSame(_ghost.transform, _ghost.GetPieceRenderer(i).transform.parent);
            }
        }

        [Test]
        public void DisabledAndInactiveRenderers_AreExcluded()
        {
            _cape.Renderer.enabled = false;
            _hair.Root.SetActive(false);

            Assert.AreEqual(CaptureStatus.Success, _ghost.CaptureFrom(_sources, _ghostMat, out int pieces));
            Assert.AreEqual(1, pieces);
            Assert.AreEqual(1, _ghost.VisiblePieceCount);
            AssertPieceMatches(0, _body);
        }

        [Test]
        public void ExcludedFirstRenderer_NextOneBecomesPivot()
        {
            _body.Renderer.enabled = false;
            _ghost.CaptureFrom(_sources, _ghostMat, out int pieces);
            Assert.AreEqual(2, pieces);
            AssertPieceMatches(0, _cape);
            AssertPieceMatches(1, _hair);
        }

        [Test]
        public void NullAndDuplicateEntries_AreSkipped()
        {
            var list = new List<SkinnedMeshRenderer> { null, _body.Renderer, _body.Renderer, _cape.Renderer, null };
            _ghost.CaptureFrom(list, _ghostMat, out int pieces);
            Assert.AreEqual(2, pieces);
        }

        [Test]
        public void NothingCapturable_ReturnsNoSources_AndHides()
        {
            _ghost.CaptureFrom(_sources, _ghostMat, out _);
            Assert.IsTrue(_ghost.IsVisible);

            foreach (SkinnedMeshRenderer r in _sources)
            {
                r.enabled = false;
            }

            Assert.AreEqual(CaptureStatus.NoSources, _ghost.CaptureFrom(_sources, _ghostMat, out int pieces));
            Assert.AreEqual(0, pieces);
            Assert.IsFalse(_ghost.IsVisible);
            Assert.AreEqual(CaptureStatus.NoSources, _ghost.CaptureFrom(new List<SkinnedMeshRenderer>(), _ghostMat, out _));
            Assert.AreEqual(CaptureStatus.NoSources, _ghost.CaptureFrom((IReadOnlyList<SkinnedMeshRenderer>)null, _ghostMat, out _));
        }

        [Test]
        public void FewerPiecesOnRecapture_ExtraPiecesHidden_AndReused()
        {
            _ghost.CaptureFrom(_sources, _ghostMat, out _);
            Assert.AreEqual(3, _ghost.PieceCapacity);

            _ghost.CaptureFrom(new List<SkinnedMeshRenderer> { _cape.Renderer }, _ghostMat, out _);
            Assert.AreEqual(3, _ghost.PieceCapacity, "pieces are kept for reuse");
            Assert.AreEqual(1, _ghost.VisiblePieceCount);
            Assert.IsTrue(_ghost.GetPieceRenderer(0).enabled);
            Assert.IsFalse(_ghost.GetPieceRenderer(1).enabled);
            Assert.IsFalse(_ghost.GetPieceRenderer(2).enabled);
        }

        [Test]
        public void Materials_KeptPerPiece_OrOverriddenForAll()
        {
            _ghost.CaptureFrom(_sources, null, out _);
            CollectionAssert.AreEqual(new[] { _bodyMat, _bodyMat }, _ghost.GetPieceRenderer(0).sharedMaterials);
            CollectionAssert.AreEqual(new[] { _capeMat, _capeMat }, _ghost.GetPieceRenderer(1).sharedMaterials);

            _ghost.CaptureFrom(_sources, _ghostMat, out _);
            for (int i = 0; i < 3; i++)
            {
                Material[] mats = _ghost.GetPieceRenderer(i).sharedMaterials;
                Assert.AreEqual(2, mats.Length, "one material per submesh");
                Assert.AreSame(_ghostMat, mats[0]);
                Assert.AreSame(_ghostMat, mats[1]);
            }
        }

        [Test]
        public void Fade_IsSynchronisedAcrossPieces()
        {
            _ghost.CaptureFrom(_sources, _ghostMat, out _);
            var settings = new AfterimageFadeSettings(1f, 1f, 0f, Color.white, null, false);
            _ghost.Begin(settings, 0f);
            _ghost.Tick(0.5f);

            var block = new MaterialPropertyBlock();
            for (int i = 0; i < 3; i++)
            {
                _ghost.GetPieceRenderer(i).GetPropertyBlock(block);
                Assert.AreEqual(_ghost.CurrentColor.a, block.GetColor(AfterimageShaderProperties.GhostColor).a, 1e-5f, $"piece {i}");
            }

            _ghost.Tick(2f);
            Assert.IsFalse(_ghost.IsVisible);
            for (int i = 0; i < 3; i++)
            {
                Assert.IsFalse(_ghost.GetPieceRenderer(i).enabled, $"piece {i} hidden with the ghost");
            }
        }

        [Test]
        public void Placement_OffsetAndScale_MoveTheWholeSilhouetteAroundThePivot()
        {
            var placement = new AfterimagePlacement(new Vector3(0f, 1f, 0f), AfterimageOffsetSpace.World, 1.5f);
            _ghost.CaptureFrom(_sources, _ghostMat, CaptureOptions.Default, placement, out _);

            // Expected: scale every vertex around the body pivot, then add the world offset.
            Vector3 pivot = _body.Root.transform.position;
            Vector3 offset = new Vector3(0f, 1f, 0f);
            for (int p = 0; p < 3; p++)
            {
                TestRig rig = p == 0 ? _body : p == 1 ? _cape : _hair;
                Matrix4x4 m = _ghost.GetPieceRenderer(p).transform.localToWorldMatrix;
                Vector3[] baked = _ghost.GetPieceMesh(p).vertices;
                for (int i = 0; i < baked.Length; i++)
                {
                    Vector3 expected = pivot + offset + (rig.ExpectedWorldVertex(i) - pivot) * 1.5f;
                    Assert.That(Vector3.Distance(expected, m.MultiplyPoint3x4(baked[i])), Is.LessThan(Tolerance), $"piece {p} vertex {i}");
                }
            }
        }

        [Test]
        public void DestroyingGhost_ReleasesEveryPieceMesh()
        {
            _ghost.CaptureFrom(_sources, _ghostMat, out _);
            var meshes = new List<Mesh>();
            for (int i = 0; i < _ghost.PieceCapacity; i++)
            {
                meshes.Add(_ghost.GetPieceMesh(i));
            }

            Object.DestroyImmediate(_ghost.gameObject);
            _ghost = null;
            foreach (Mesh mesh in meshes)
            {
                Assert.IsTrue(mesh == null, "mesh destroyed with the ghost");
            }
        }

        [Test]
        public void ReservePieces_CreatesPiecesUpFront()
        {
            _ghost.ReservePieces(4);
            Assert.AreEqual(4, _ghost.PieceCapacity);
            Assert.AreEqual(0, _ghost.VisiblePieceCount);
            _ghost.CaptureFrom(_sources, _ghostMat, out _);
            Assert.AreEqual(4, _ghost.PieceCapacity, "no new piece needed");
        }
    }
}
