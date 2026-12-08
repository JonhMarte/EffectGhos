using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimageInstanceTests
    {
        private const float Tolerance = 1e-4f;
        private TestRig _rig;
        private AfterimageInstance _ghost;
        private Material _matA;
        private Material _matB;
        private Material _ghostMat;

        [SetUp]
        public void SetUp()
        {
            _rig = TestRig.Create();
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            Assert.IsNotNull(shader, "URP Unlit shader not found");
            _matA = new Material(shader) { name = "A" };
            _matB = new Material(shader) { name = "B" };
            _ghostMat = new Material(shader) { name = "Ghost" };
            _rig.Renderer.sharedMaterials = new[] { _matA, _matB };
            _ghost = AfterimageInstance.Create("Test Ghost");
        }

        [TearDown]
        public void TearDown()
        {
            if (_ghost != null)
            {
                Object.DestroyImmediate(_ghost.gameObject);
            }

            _rig.Destroy();
            Object.DestroyImmediate(_matA);
            Object.DestroyImmediate(_matB);
            Object.DestroyImmediate(_ghostMat);
        }

        private void AssertGhostMatchesSkinning()
        {
            Matrix4x4 m = _ghost.Piece.localToWorldMatrix;
            Vector3[] baked = _ghost.Mesh.vertices;
            Assert.AreEqual(_rig.SourceMesh.vertexCount, baked.Length);
            for (int i = 0; i < baked.Length; i++)
            {
                Vector3 expected = _rig.ExpectedWorldVertex(i);
                Vector3 actual = m.MultiplyPoint3x4(baked[i]);
                Assert.That(Vector3.Distance(expected, actual), Is.LessThan(Tolerance),
                    $"vertex {i}: expected {expected:F5}, got {actual:F5}");
            }
        }

        [Test]
        public void Create_BuildsHiddenRendererWithOwnedMesh()
        {
            Assert.IsNotNull(_ghost.Mesh);
            Assert.IsNotNull(_ghost.Renderer);
            Assert.IsFalse(_ghost.IsVisible);
            Assert.AreSame(_ghost.Mesh, _ghost.Piece.GetComponent<MeshFilter>().sharedMesh);
            Assert.IsNull(_ghost.GetComponentInChildren<Animator>());
            Assert.IsNull(_ghost.GetComponentInChildren<SkinnedMeshRenderer>());
        }

        [Test]
        public void Create_InEditMode_IsNotSavedWithScene()
        {
            Assert.AreEqual(HideFlags.DontSave, _ghost.gameObject.hideFlags & HideFlags.DontSave);
            Assert.AreEqual(HideFlags.DontSave, _ghost.Piece.gameObject.hideFlags & HideFlags.DontSave);
        }

        [Test]
        public void Renderer_HasGhostFriendlySettings()
        {
            MeshRenderer r = _ghost.Renderer;
            Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode);
            Assert.IsFalse(r.receiveShadows);
            Assert.AreEqual(MotionVectorGenerationMode.ForceNoMotion, r.motionVectorGenerationMode);
        }

        [Test]
        public void CaptureFrom_ShowsPoseInWorld()
        {
            _rig.Root.transform.SetPositionAndRotation(new Vector3(2f, 1f, -3f), Quaternion.Euler(0f, 75f, 0f));
            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, 35f);

            Assert.AreEqual(CaptureStatus.Success, _ghost.CaptureFrom(_rig.Renderer, _ghostMat));
            Assert.IsTrue(_ghost.IsVisible);
            Assert.AreNotSame(_rig.SourceMesh, _ghost.Mesh);
            AssertGhostMatchesSkinning();
        }

        [Test]
        public void CaptureFrom_ScaledCharacter_ShowsPoseInWorld()
        {
            _rig.Root.transform.localScale = new Vector3(1.5f, 0.5f, 2f);
            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, -20f);

            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            AssertGhostMatchesSkinning();
        }

        [Test]
        public void CaptureFrom_ScaledGhostRoot_IsCompensated()
        {
            _ghost.transform.localScale = new Vector3(2f, 2f, 2f);
            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, 15f);

            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            AssertGhostMatchesSkinning();
        }

        [Test]
        public void Ghost_KeepsPose_WhileCharacterKeepsAnimating()
        {
            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, 40f);
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);

            Matrix4x4 m = _ghost.Piece.localToWorldMatrix;
            Vector3[] before = _ghost.Mesh.vertices;

            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, -40f);
            _rig.Root.transform.position = new Vector3(10f, 0f, 0f);

            Assert.AreEqual(m, _ghost.Piece.localToWorldMatrix);
            CollectionAssert.AreEqual(before, _ghost.Mesh.vertices);
        }

        [Test]
        public void OverrideMaterial_IsUsedForEverySubmesh_WithoutInstancing()
        {
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);

            Material[] mats = _ghost.Renderer.sharedMaterials;
            Assert.AreEqual(2, mats.Length);
            Assert.AreSame(_ghostMat, mats[0]);
            Assert.AreSame(_ghostMat, mats[1]);
        }

        [Test]
        public void NullOverride_KeepsSourceMaterialsInOrder()
        {
            _ghost.CaptureFrom(_rig.Renderer, null);

            Material[] mats = _ghost.Renderer.sharedMaterials;
            Assert.AreEqual(2, mats.Length);
            Assert.AreSame(_matA, mats[0]);
            Assert.AreSame(_matB, mats[1]);
        }

        [Test]
        public void Layer_IsCopiedFromSource()
        {
            _rig.Root.layer = 5;
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            Assert.AreEqual(5, _ghost.Piece.gameObject.layer);
        }

        [Test]
        public void FailedCapture_HidesGhost_AndKeepsMesh()
        {
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            Mesh mesh = _ghost.Mesh;

            _rig.Renderer.enabled = false;
            Assert.AreEqual(CaptureStatus.RendererDisabled, _ghost.CaptureFrom(_rig.Renderer, _ghostMat));
            Assert.IsFalse(_ghost.IsVisible);
            Assert.AreSame(mesh, _ghost.Mesh);
        }

        [Test]
        public void Recapture_ReusesSameMesh()
        {
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            Mesh first = _ghost.Mesh;

            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, 60f);
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);

            Assert.AreSame(first, _ghost.Mesh);
            AssertGhostMatchesSkinning();
        }

        [Test]
        public void Hide_StopsDrawing()
        {
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            _ghost.Hide();
            Assert.IsFalse(_ghost.IsVisible);
        }

        [Test]
        public void DestroyingGhost_ReleasesItsMesh()
        {
            Mesh mesh = _ghost.Mesh;
            Object.DestroyImmediate(_ghost.gameObject);
            _ghost = null;

            Assert.IsTrue(mesh == null, "the owned mesh must be destroyed with the ghost");
        }

        [Test]
        public void Placement_WorldOffset_MovesGhost()
        {
            _rig.Root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var placement = new AfterimagePlacement(new Vector3(0f, 0.5f, 1f), AfterimageOffsetSpace.World, 1f);
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat, CaptureOptions.Default, placement);

            Vector3 expected = _rig.Root.transform.position + new Vector3(0f, 0.5f, 1f);
            Assert.That(Vector3.Distance(expected, _ghost.Piece.position), Is.LessThan(Tolerance));
        }

        [Test]
        public void Placement_LocalOffset_FollowsCharacterRotation()
        {
            _rig.Root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var placement = new AfterimagePlacement(new Vector3(0f, 0f, -1f), AfterimageOffsetSpace.Local, 1f);
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat, CaptureOptions.Default, placement);

            // Local -Z of a character facing +X (yaw 90) is world -X.
            Vector3 expected = _rig.Root.transform.position + new Vector3(-1f, 0f, 0f);
            Assert.That(Vector3.Distance(expected, _ghost.Piece.position), Is.LessThan(Tolerance));
        }

        [Test]
        public void Placement_Scale_MultipliesAroundPivot()
        {
            _rig.Root.transform.position = new Vector3(3f, 0f, 0f);
            var placement = new AfterimagePlacement(Vector3.zero, AfterimageOffsetSpace.World, 2f);
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat, CaptureOptions.Default, placement);

            Matrix4x4 m = _ghost.Piece.localToWorldMatrix;
            Vector3[] baked = _ghost.Mesh.vertices;
            for (int i = 0; i < baked.Length; i++)
            {
                Vector3 pivot = _rig.Root.transform.position;
                Vector3 expected = pivot + (_rig.ExpectedWorldVertex(i) - pivot) * 2f;
                Assert.That(Vector3.Distance(expected, m.MultiplyPoint3x4(baked[i])), Is.LessThan(Tolerance), $"vertex {i}");
            }
        }

        [Test]
        public void Placement_Default_IsIdentity()
        {
            _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, 30f);
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat, CaptureOptions.Default, default(AfterimagePlacement));
            AssertGhostMatchesSkinning();
        }

        [Test]
        public void DestroyingCharacter_DoesNotAffectExistingGhost()
        {
            _ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            Object.DestroyImmediate(_rig.Root);

            Assert.IsTrue(_ghost.IsVisible);
            Assert.IsNotNull(_ghost.Mesh);
            Assert.Greater(_ghost.Mesh.vertexCount, 0);
        }
    }
}
