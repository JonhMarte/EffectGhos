using System.Collections.Generic;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Tests
{
    /// <summary>
    /// Procedural two-bone skinned strip used by the tests, so they need no model assets.
    /// Vertices at y = 0 follow Bone0, vertices at y = 1 and y = 2 follow Bone1.
    /// Two submeshes: the lower quad and the upper quad.
    /// </summary>
    internal sealed class TestRig
    {
        public GameObject Root;
        public SkinnedMeshRenderer Renderer;
        public Transform Bone0;
        public Transform Bone1;
        public Mesh SourceMesh;

        private readonly List<Object> _owned = new List<Object>();

        public static TestRig Create(string name = "Test Rig")
        {
            var rig = new TestRig();

            rig.Root = new GameObject(name);
            rig.Bone0 = new GameObject("Bone0").transform;
            rig.Bone0.SetParent(rig.Root.transform, false);
            rig.Bone1 = new GameObject("Bone1").transform;
            rig.Bone1.SetParent(rig.Bone0, false);
            rig.Bone1.localPosition = new Vector3(0f, 1f, 0f);

            var mesh = new Mesh { name = "Test Strip" };
            mesh.vertices = new[]
            {
                new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f), new Vector3(1f, 1f, 0f),
                new Vector3(0f, 2f, 0f), new Vector3(1f, 2f, 0f),
            };
            mesh.subMeshCount = 2;
            mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            mesh.SetTriangles(new[] { 2, 4, 3, 3, 4, 5 }, 1);

            var weights = new BoneWeight[6];
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i].boneIndex0 = i < 2 ? 0 : 1;
                weights[i].weight0 = 1f;
            }

            mesh.boneWeights = weights;

            // Bind pose = bone world-to-local at bind time * renderer local-to-world at bind time.
            Matrix4x4 rendererToWorld = rig.Root.transform.localToWorldMatrix;
            mesh.bindposes = new[]
            {
                rig.Bone0.worldToLocalMatrix * rendererToWorld,
                rig.Bone1.worldToLocalMatrix * rendererToWorld,
            };
            mesh.RecalculateBounds();

            rig.SourceMesh = mesh;
            rig._owned.Add(mesh);

            rig.Renderer = rig.Root.AddComponent<SkinnedMeshRenderer>();
            rig.Renderer.bones = new[] { rig.Bone0, rig.Bone1 };
            rig.Renderer.rootBone = rig.Bone0;
            rig.Renderer.sharedMesh = mesh;
            rig.Renderer.updateWhenOffscreen = true;

            return rig;
        }

        public Mesh NewTarget()
        {
            Mesh target = AfterimageObjectUtility.CreateOwnedMesh("Test Target");
            _owned.Add(target);
            return target;
        }

        /// <summary>Linear-blend-skinning reference: where the source vertex should be in world space now.</summary>
        public Vector3 ExpectedWorldVertex(int index)
        {
            Vector3 v = SourceMesh.vertices[index];
            BoneWeight w = SourceMesh.boneWeights[index];
            Transform bone = w.boneIndex0 == 0 ? Bone0 : Bone1;
            Matrix4x4 bind = SourceMesh.bindposes[w.boneIndex0];
            return bone.localToWorldMatrix.MultiplyPoint3x4(bind.MultiplyPoint3x4(v));
        }

        public void Destroy()
        {
            if (Root != null)
            {
                Object.DestroyImmediate(Root);
            }

            foreach (Object o in _owned)
            {
                if (o != null)
                {
                    Object.DestroyImmediate(o);
                }
            }

            _owned.Clear();
        }
    }
}
