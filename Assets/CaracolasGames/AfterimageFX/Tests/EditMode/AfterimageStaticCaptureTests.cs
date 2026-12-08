using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimageStaticCaptureTests
    {
        private const float Tolerance = 1e-4f;

        private readonly List<Object> _cleanup = new List<Object>();
        private Mesh _mesh;      // 3 submeshes, shared by the static parts
        private Material[] _mats;
        private Material _ghostMat;
        private AfterimageInstance _ghost;

        [SetUp]
        public void SetUp()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            _mats = new[] { Track(new Material(shader) { name = "M0" }), Track(new Material(shader) { name = "M1" }), Track(new Material(shader) { name = "M2" }) };
            _ghostMat = Track(new Material(shader) { name = "Ghost" });
            _mesh = Track(CreateThreeSubmeshMesh());
            _ghost = AfterimageInstance.Create("Static Ghost");
        }

        [TearDown]
        public void TearDown()
        {
            if (_ghost != null)
            {
                Object.DestroyImmediate(_ghost.gameObject);
            }

            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null)
                {
                    Object.DestroyImmediate(_cleanup[i]);
                }
            }

            _cleanup.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            _cleanup.Add(obj);
            return obj;
        }

        private static Mesh CreateThreeSubmeshMesh()
        {
            var mesh = new Mesh { name = "Three Submeshes" };
            mesh.SetVertices(new List<Vector3>
            {
                new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f),
                new Vector3(1f, 1f, 0f), new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, 1f),
            });
            mesh.subMeshCount = 3;
            mesh.SetTriangles(new[] { 0, 1, 2 }, 0);
            mesh.SetTriangles(new[] { 1, 3, 2 }, 1);
            mesh.SetTriangles(new[] { 0, 4, 5 }, 2);
            mesh.RecalculateBounds();
            return mesh;
        }

        private MeshRenderer CreateStatic(string name, Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale, Transform parent = null)
        {
            var go = Track(new GameObject(name));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = _mats;
            return r;
        }

        private void AssertPieceMatchesStatic(int piece, MeshRenderer source, float scale = 1f, Vector3 pivot = default)
        {
            Matrix4x4 ghostM = _ghost.GetPieceRenderer(piece).transform.localToWorldMatrix;
            Matrix4x4 sourceM = source.transform.localToWorldMatrix;
            Vector3[] v = _ghost.GetPieceMesh(piece).vertices;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 expected = pivot + (sourceM.MultiplyPoint3x4(v[i]) - pivot) * scale;
                Assert.That(Vector3.Distance(expected, ghostM.MultiplyPoint3x4(v[i])), Is.LessThan(Tolerance), $"piece {piece} vertex {i}");
            }
        }

        // ---- StaticPoseCapture ------------------------------------------------------

        [Test]
        public void TryCapture_ReferencesSharedMesh_AndRecordsTransform()
        {
            MeshRenderer r = CreateStatic("Sword", _mesh, new Vector3(1f, 2f, 3f), Quaternion.Euler(0f, 45f, 10f), new Vector3(2f, 1f, 0.5f));
            Vector3[] before = _mesh.vertices;

            Assert.AreEqual(CaptureStatus.Success, StaticPoseCapture.TryCapture(r, CaptureOptions.Default, out CapturedPose pose));
            Assert.AreSame(_mesh, pose.Mesh, "reference, not a copy");
            Assert.AreSame(_mesh, r.GetComponent<MeshFilter>().sharedMesh, "source filter untouched (no instancing)");
            Assert.AreEqual(3, pose.SubMeshCount);
            Assert.That(Vector3.Distance(r.transform.position, pose.Position), Is.LessThan(Tolerance));
            Assert.That(Quaternion.Angle(r.transform.rotation, pose.Rotation), Is.LessThan(0.1f));
            Assert.That(Vector3.Distance(r.transform.lossyScale, pose.Scale), Is.LessThan(Tolerance));
            CollectionAssert.AreEqual(before, _mesh.vertices, "source mesh not modified");
        }

        [Test]
        public void TryCapture_InvalidSources_ReportReason()
        {
            Assert.AreEqual(CaptureStatus.NullRenderer, StaticPoseCapture.TryCapture(null, CaptureOptions.Default, out _));

            MeshRenderer r = CreateStatic("Part", _mesh, Vector3.zero, Quaternion.identity, Vector3.one);
            r.enabled = false;
            Assert.AreEqual(CaptureStatus.RendererDisabled, StaticPoseCapture.TryCapture(r, CaptureOptions.Default, out _));
            Assert.AreEqual(CaptureStatus.Success, StaticPoseCapture.TryCapture(r, new CaptureOptions(false, false, allowDisabledRenderer: true), out _));
            r.enabled = true;

            r.gameObject.SetActive(false);
            Assert.AreEqual(CaptureStatus.GameObjectInactive, StaticPoseCapture.TryCapture(r, CaptureOptions.Default, out _));
            r.gameObject.SetActive(true);

            r.GetComponent<MeshFilter>().sharedMesh = null;
            Assert.AreEqual(CaptureStatus.MissingSourceMesh, StaticPoseCapture.TryCapture(r, CaptureOptions.Default, out _));

            r.GetComponent<MeshFilter>().sharedMesh = Track(new Mesh());
            Assert.AreEqual(CaptureStatus.EmptySourceMesh, StaticPoseCapture.TryCapture(r, CaptureOptions.Default, out _));

            var noFilter = Track(new GameObject("No Filter")).AddComponent<MeshRenderer>();
            Assert.AreEqual(CaptureStatus.MissingSourceMesh, StaticPoseCapture.TryCapture(noFilter, CaptureOptions.Default, out CapturedPose pose));
            Assert.IsFalse(pose.IsValid);
        }

        // ---- static pieces in a ghost ---------------------------------------------

        [Test]
        public void StaticPiece_DrawsSourceMeshAtItsPose_WithoutOwningIt()
        {
            MeshRenderer r = CreateStatic("Helmet", _mesh, new Vector3(-2f, 1f, 0f), Quaternion.Euler(20f, 30f, 0f), new Vector3(1.5f, 0.5f, 1f));
            Assert.AreEqual(CaptureStatus.Success, _ghost.CaptureFrom(null, new[] { r }, _ghostMat, CaptureOptions.Default, AfterimagePlacement.Identity, out int pieces));

            Assert.AreEqual(1, pieces);
            Assert.AreSame(_mesh, _ghost.GetPieceMesh(0));
            Assert.IsFalse(_ghost.OwnsPieceMesh(0));
            AssertPieceMatchesStatic(0, r);
        }

        [Test]
        public void SharedMesh_TwoParts_BothReferenceIt_AndSurviveGhostDestruction()
        {
            MeshRenderer a = CreateStatic("Pad L", _mesh, new Vector3(-1f, 0f, 0f), Quaternion.identity, Vector3.one);
            MeshRenderer b = CreateStatic("Pad R", _mesh, new Vector3(1f, 0f, 0f), Quaternion.Euler(0f, 180f, 0f), Vector3.one);
            _ghost.CaptureFrom(null, new[] { a, b }, _ghostMat, CaptureOptions.Default, AfterimagePlacement.Identity, out int pieces);

            Assert.AreEqual(2, pieces);
            Assert.AreSame(_mesh, _ghost.GetPieceMesh(0));
            Assert.AreSame(_mesh, _ghost.GetPieceMesh(1));
            AssertPieceMatchesStatic(0, a);
            AssertPieceMatchesStatic(1, b);

            Object.DestroyImmediate(_ghost.gameObject);
            _ghost = null;
            Assert.IsTrue(_mesh != null, "the ghost never destroys a static source mesh");
            Assert.AreEqual(6, _mesh.vertexCount);
        }

        [Test]
        public void Submeshes_KeepMaterials_OrOverrideEach()
        {
            MeshRenderer r = CreateStatic("Gem", _mesh, Vector3.zero, Quaternion.identity, Vector3.one);

            _ghost.CaptureFrom(null, new[] { r }, null, CaptureOptions.Default, AfterimagePlacement.Identity, out _);
            CollectionAssert.AreEqual(_mats, _ghost.GetPieceRenderer(0).sharedMaterials);

            _ghost.CaptureFrom(null, new[] { r }, _ghostMat, CaptureOptions.Default, AfterimagePlacement.Identity, out _);
            CollectionAssert.AreEqual(new[] { _ghostMat, _ghostMat, _ghostMat }, _ghost.GetPieceRenderer(0).sharedMaterials);
        }

        [Test]
        public void DisabledInactiveNullAndDuplicate_StaticParts_AreSkipped()
        {
            MeshRenderer ok = CreateStatic("Ok", _mesh, Vector3.zero, Quaternion.identity, Vector3.one);
            MeshRenderer disabled = CreateStatic("Disabled", _mesh, Vector3.zero, Quaternion.identity, Vector3.one);
            disabled.enabled = false;
            MeshRenderer inactive = CreateStatic("Inactive", _mesh, Vector3.zero, Quaternion.identity, Vector3.one);
            inactive.gameObject.SetActive(false);

            _ghost.CaptureFrom(null, new[] { null, disabled, ok, inactive, ok }, _ghostMat, CaptureOptions.Default, AfterimagePlacement.Identity, out int pieces);
            Assert.AreEqual(1, pieces);
        }

        [Test]
        public void Mixed_SkinnedAndStatic_OneGhost_PivotIsSkinned()
        {
            TestRig rig = TestRig.Create("Body");
            try
            {
                rig.Root.transform.SetPositionAndRotation(new Vector3(2f, 0f, 1f), Quaternion.Euler(0f, 60f, 0f));
                rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, 20f);
                MeshRenderer sword = CreateStatic("Sword", _mesh, Vector3.zero, Quaternion.identity, Vector3.one, rig.Bone1);
                sword.transform.localPosition = new Vector3(0.3f, 0.5f, 0f);

                var placement = new AfterimagePlacement(Vector3.zero, AfterimageOffsetSpace.World, 2f);
                _ghost.CaptureFrom(new[] { rig.Renderer }, new[] { sword }, _ghostMat, CaptureOptions.Default, placement, out int pieces);

                Assert.AreEqual(2, pieces);
                Assert.IsTrue(_ghost.OwnsPieceMesh(0), "skinned piece draws the ghost's baked mesh");
                Assert.IsFalse(_ghost.OwnsPieceMesh(1), "static piece references the source");

                Vector3 pivot = rig.Root.transform.position;
                Matrix4x4 m0 = _ghost.GetPieceRenderer(0).transform.localToWorldMatrix;
                Vector3[] baked = _ghost.GetPieceMesh(0).vertices;
                for (int i = 0; i < baked.Length; i++)
                {
                    Vector3 expected = pivot + (rig.ExpectedWorldVertex(i) - pivot) * 2f;
                    Assert.That(Vector3.Distance(expected, m0.MultiplyPoint3x4(baked[i])), Is.LessThan(Tolerance), $"skinned vertex {i}");
                }

                AssertPieceMatchesStatic(1, sword, 2f, pivot);
            }
            finally
            {
                rig.Destroy();
            }
        }

        [Test]
        public void StaticOnly_FirstStaticIsPivot()
        {
            MeshRenderer a = CreateStatic("A", _mesh, new Vector3(3f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            MeshRenderer b = CreateStatic("B", _mesh, new Vector3(4f, 1f, 0f), Quaternion.identity, Vector3.one);
            var placement = new AfterimagePlacement(Vector3.zero, AfterimageOffsetSpace.World, 0.5f);
            _ghost.CaptureFrom(null, new[] { a, b }, _ghostMat, CaptureOptions.Default, placement, out _);

            Assert.That(Vector3.Distance(a.transform.position, _ghost.transform.position), Is.LessThan(Tolerance));
            AssertPieceMatchesStatic(0, a, 0.5f, a.transform.position);
            AssertPieceMatchesStatic(1, b, 0.5f, a.transform.position);
        }

        [Test]
        public void HidingOrReusingAPiece_DropsTheStaticReference()
        {
            MeshRenderer r = CreateStatic("Part", _mesh, Vector3.zero, Quaternion.identity, Vector3.one);
            _ghost.CaptureFrom(null, new[] { r }, _ghostMat, CaptureOptions.Default, AfterimagePlacement.Identity, out _);
            Assert.IsFalse(_ghost.OwnsPieceMesh(0));

            _ghost.Hide();
            Assert.IsTrue(_ghost.OwnsPieceMesh(0), "hidden piece no longer references the user's mesh");

            TestRig rig = TestRig.Create();
            try
            {
                _ghost.CaptureFrom(null, new[] { r }, _ghostMat, CaptureOptions.Default, AfterimagePlacement.Identity, out _);
                Assert.AreEqual(CaptureStatus.Success, _ghost.CaptureFrom(rig.Renderer, _ghostMat));
                Assert.IsTrue(_ghost.OwnsPieceMesh(0), "a skinned recapture draws the owned mesh again");
                Assert.AreEqual(rig.SourceMesh.vertexCount, _ghost.GetPieceMesh(0).vertexCount);
            }
            finally
            {
                rig.Destroy();
            }
        }

        [Test]
        public void SourceMeshDestroyed_WhileGhostVisible_DoesNotThrow()
        {
            Mesh temp = Object.Instantiate(_mesh);
            MeshRenderer r = CreateStatic("Temp", temp, Vector3.zero, Quaternion.identity, Vector3.one);
            _ghost.CaptureFrom(null, new[] { r }, _ghostMat, CaptureOptions.Default, AfterimagePlacement.Identity, out _);
            _ghost.Begin(new AfterimageFadeSettings(1f, 1f, 0f, Color.white), 0f);

            Object.DestroyImmediate(temp);
            Assert.DoesNotThrow(() => _ghost.Tick(0.5f));
            Assert.DoesNotThrow(() => _ghost.Tick(2f));
            Assert.IsFalse(_ghost.IsVisible);
        }

        [Test]
        public void GhostNeverCapturesItsOwnPieces()
        {
            MeshRenderer r = CreateStatic("Part", _mesh, Vector3.zero, Quaternion.identity, Vector3.one);
            _ghost.CaptureFrom(null, new[] { r }, _ghostMat, CaptureOptions.Default, AfterimagePlacement.Identity, out _);

            MeshRenderer own = _ghost.GetPieceRenderer(0);
            Assert.AreEqual(CaptureStatus.NoSources,
                _ghost.CaptureFrom(null, new[] { own }, _ghostMat, CaptureOptions.Default, AfterimagePlacement.Identity, out _));
        }
    }
}
