using NUnit.Framework;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class SkinnedPoseCaptureTests
    {
        private const float Tolerance = 1e-4f;
        private TestRig _rig;

        [SetUp]
        public void SetUp()
        {
            _rig = TestRig.Create();
        }

        [TearDown]
        public void TearDown()
        {
            _rig.Destroy();
        }

        private static void AssertClose(Vector3 expected, Vector3 actual, string label)
        {
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(Tolerance),
                $"{label}: expected {expected:F5}, got {actual:F5}");
        }

        private void AssertBakedMatchesSkinning(CapturedPose pose)
        {
            Vector3[] baked = pose.Mesh.vertices;
            Assert.AreEqual(_rig.SourceMesh.vertexCount, baked.Length, "vertex count");
            Matrix4x4 m = pose.LocalToWorld;
            for (int i = 0; i < baked.Length; i++)
            {
                AssertClose(_rig.ExpectedWorldVertex(i), m.MultiplyPoint3x4(baked[i]), $"vertex {i}");
            }
        }

        // ---- validation ------------------------------------------------------------

        [Test]
        public void NullRenderer_ReturnsNullRenderer()
        {
            Mesh target = _rig.NewTarget();
            Assert.AreEqual(CaptureStatus.NullRenderer, SkinnedPoseCapture.TryCapture(null, target, out CapturedPose pose));
            Assert.IsFalse(pose.IsValid);
        }

        [Test]
        public void DestroyedRenderer_ReturnsNullRenderer()
        {
            Mesh target = _rig.NewTarget();
            SkinnedMeshRenderer renderer = _rig.Renderer;
            Object.DestroyImmediate(renderer);
            Assert.AreEqual(CaptureStatus.NullRenderer, SkinnedPoseCapture.TryCapture(renderer, target, out _));
        }

        [Test]
        public void NullTarget_ReturnsNullTargetMesh()
        {
            Assert.AreEqual(CaptureStatus.NullTargetMesh, SkinnedPoseCapture.TryCapture(_rig.Renderer, null, out _));
        }

        [Test]
        public void DisabledRenderer_IsRejectedByDefault_AndAllowedByOption()
        {
            Mesh target = _rig.NewTarget();
            _rig.Renderer.enabled = false;

            Assert.AreEqual(CaptureStatus.RendererDisabled, SkinnedPoseCapture.TryCapture(_rig.Renderer, target, out _));
            Assert.AreEqual(0, target.vertexCount, "target must be untouched on failure");

            var allow = new CaptureOptions(bakeScaleIntoVertices: false, recalculateBounds: false, allowDisabledRenderer: true);
            Assert.AreEqual(CaptureStatus.Success, SkinnedPoseCapture.TryCapture(_rig.Renderer, target, allow, out CapturedPose pose));
            AssertBakedMatchesSkinning(pose);
        }

        [Test]
        public void InactiveGameObject_ReturnsGameObjectInactive_EvenWhenDisabledAllowed()
        {
            Mesh target = _rig.NewTarget();
            _rig.Root.SetActive(false);
            var allow = new CaptureOptions(true, false, true);
            Assert.AreEqual(CaptureStatus.GameObjectInactive, SkinnedPoseCapture.TryCapture(_rig.Renderer, target, allow, out _));
        }

        [Test]
        public void MissingSharedMesh_ReturnsMissingSourceMesh()
        {
            Mesh target = _rig.NewTarget();
            _rig.Renderer.sharedMesh = null;
            Assert.AreEqual(CaptureStatus.MissingSourceMesh, SkinnedPoseCapture.TryCapture(_rig.Renderer, target, out _));
        }

        [Test]
        public void EmptySharedMesh_ReturnsEmptySourceMesh()
        {
            Mesh target = _rig.NewTarget();
            Mesh empty = _rig.NewTarget();
            _rig.Renderer.sharedMesh = empty;
            Assert.AreEqual(CaptureStatus.EmptySourceMesh, SkinnedPoseCapture.TryCapture(_rig.Renderer, target, out _));
        }

        [Test]
        public void TargetIsSourceMesh_IsRefused_AndSourceUntouched()
        {
            Vector3[] before = _rig.SourceMesh.vertices;
            Assert.AreEqual(CaptureStatus.TargetIsSourceMesh,
                SkinnedPoseCapture.TryCapture(_rig.Renderer, _rig.SourceMesh, out _));
            CollectionAssert.AreEqual(before, _rig.SourceMesh.vertices);
        }

        // ---- pose ------------------------------------------------------------------

        [Test]
        public void BindPose_BakedVerticesMatchWorldPositions()
        {
            Mesh target = _rig.NewTarget();
            Assert.AreEqual(CaptureStatus.Success, SkinnedPoseCapture.TryCapture(_rig.Renderer, target, out CapturedPose pose));
            Assert.AreSame(target, pose.Mesh);
            AssertBakedMatchesSkinning(pose);
        }

        [Test]
        public void BentPose_IsCaptured()
        {
            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _rig.Bone1.localPosition += new Vector3(0.5f, 0f, 0f);

            Mesh target = _rig.NewTarget();
            Assert.AreEqual(CaptureStatus.Success, SkinnedPoseCapture.TryCapture(_rig.Renderer, target, out CapturedPose pose));
            AssertBakedMatchesSkinning(pose);
        }

        [Test]
        public void CapturedPose_IsFrozen_WhenCharacterKeepsMoving()
        {
            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, 30f);
            Mesh target = _rig.NewTarget();
            SkinnedPoseCapture.TryCapture(_rig.Renderer, target, out CapturedPose pose);

            Matrix4x4 m = pose.LocalToWorld;
            var worldAtCapture = new Vector3[target.vertexCount];
            Vector3[] baked = target.vertices;
            for (int i = 0; i < baked.Length; i++)
            {
                worldAtCapture[i] = m.MultiplyPoint3x4(baked[i]);
            }

            // Character keeps animating and moving after the capture.
            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, -60f);
            _rig.Root.transform.position = new Vector3(5f, 0f, 0f);

            Vector3[] bakedAfter = target.vertices;
            for (int i = 0; i < bakedAfter.Length; i++)
            {
                AssertClose(worldAtCapture[i], m.MultiplyPoint3x4(bakedAfter[i]), $"vertex {i}");
            }
        }

        [Test]
        public void MovedAndRotatedCharacter_IsPlacedCorrectly()
        {
            _rig.Root.transform.SetPositionAndRotation(new Vector3(3f, -2f, 7f), Quaternion.Euler(10f, 120f, -5f));
            _rig.Bone1.localRotation = Quaternion.Euler(20f, 0f, 15f);

            Mesh target = _rig.NewTarget();
            SkinnedPoseCapture.TryCapture(_rig.Renderer, target, out CapturedPose pose);
            AssertBakedMatchesSkinning(pose);
        }

        [TestCase(true, 2f, 2f, 2f)]
        [TestCase(false, 2f, 2f, 2f)]
        [TestCase(true, 0.5f, 3f, 1.5f)]
        [TestCase(false, 0.5f, 3f, 1.5f)]
        public void ScaledParent_IsPlacedCorrectly(bool bakeScaleIntoVertices, float sx, float sy, float sz)
        {
            var parent = new GameObject("Scaled Parent");
            try
            {
                parent.transform.localScale = new Vector3(sx, sy, sz);
                _rig.Root.transform.SetParent(parent.transform, false);
                _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, 25f);

                Mesh target = _rig.NewTarget();
                var options = new CaptureOptions(bakeScaleIntoVertices, false, false);
                Assert.AreEqual(CaptureStatus.Success, SkinnedPoseCapture.TryCapture(_rig.Renderer, target, options, out CapturedPose pose));

                if (bakeScaleIntoVertices)
                {
                    Assert.AreEqual(Vector3.one, pose.Scale);
                }
                else
                {
                    AssertClose(new Vector3(sx, sy, sz), pose.Scale, "pose scale");
                }

                AssertBakedMatchesSkinning(pose);
            }
            finally
            {
                _rig.Root.transform.SetParent(null, false);
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void RootBoneOtherThanRenderer_DoesNotChangePlacement()
        {
            _rig.Renderer.rootBone = _rig.Bone1;
            _rig.Bone0.localPosition = new Vector3(0f, 0.25f, 0f);
            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, 40f);

            Mesh target = _rig.NewTarget();
            SkinnedPoseCapture.TryCapture(_rig.Renderer, target, out CapturedPose pose);
            AssertBakedMatchesSkinning(pose);
        }

        // ---- mesh data -------------------------------------------------------------

        [Test]
        public void Submeshes_ArePreserved()
        {
            Mesh target = _rig.NewTarget();
            SkinnedPoseCapture.TryCapture(_rig.Renderer, target, out CapturedPose pose);

            Assert.AreEqual(2, pose.SubMeshCount);
            Assert.AreEqual(2, target.subMeshCount);
            for (int s = 0; s < 2; s++)
            {
                CollectionAssert.AreEqual(_rig.SourceMesh.GetTriangles(s), target.GetTriangles(s), $"submesh {s}");
            }
        }

        [Test]
        public void SourceMesh_IsNotModified()
        {
            Vector3[] before = _rig.SourceMesh.vertices;
            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, 90f);

            SkinnedPoseCapture.TryCapture(_rig.Renderer, _rig.NewTarget(), out _);

            CollectionAssert.AreEqual(before, _rig.SourceMesh.vertices);
        }

        [Test]
        public void ReusingTarget_OverwritesPreviousPose()
        {
            Mesh target = _rig.NewTarget();
            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, 30f);
            SkinnedPoseCapture.TryCapture(_rig.Renderer, target, out _);

            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, -30f);
            SkinnedPoseCapture.TryCapture(_rig.Renderer, target, out CapturedPose pose);

            AssertBakedMatchesSkinning(pose);
            Assert.AreEqual(2, target.subMeshCount);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BakedBounds_ContainAllVertices(bool recalculateBounds)
        {
            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, 70f);
            Mesh target = _rig.NewTarget();
            var options = new CaptureOptions(true, recalculateBounds, false);
            SkinnedPoseCapture.TryCapture(_rig.Renderer, target, options, out _);

            Bounds b = target.bounds;
            b.Expand(Tolerance * 2f);
            foreach (Vector3 v in target.vertices)
            {
                Assert.IsTrue(b.Contains(v), $"bounds {b} do not contain {v}");
            }
        }

        [Test]
        public void OwnedMesh_IsDontSave_AndSafeDestroyIsIdempotent()
        {
            Mesh mesh = AfterimageObjectUtility.CreateOwnedMesh("x");
            Assert.AreEqual(HideFlags.DontSave, mesh.hideFlags & HideFlags.DontSave);
            AfterimageObjectUtility.SafeDestroy(mesh);
            Assert.IsTrue(mesh == null);
            Assert.DoesNotThrow(() => AfterimageObjectUtility.SafeDestroy(mesh));
        }
    }
}
