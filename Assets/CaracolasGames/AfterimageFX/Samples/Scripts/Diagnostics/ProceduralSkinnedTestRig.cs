using UnityEngine;

namespace CaracolasGames.AfterimageFX.Samples
{
    /// <summary>
    /// PLACEHOLDER test subject (not a character): builds a skinned tube with a chain of bones at
    /// runtime and animates it, so Afterimage FX can be tested without any model asset.
    /// The tube has two submeshes (lower and upper half) to exercise multi-material capture.
    /// </summary>
    /// <remarks>
    /// Ownership: the generated mesh is created in Awake and destroyed in OnDestroy by this component.
    /// Bones are child GameObjects and are destroyed with it.
    /// </remarks>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Diagnostics/Procedural Skinned Test Rig")]
    [RequireComponent(typeof(SkinnedMeshRenderer))]
    public sealed class ProceduralSkinnedTestRig : MonoBehaviour
    {
        [Header("Shape")]
        [SerializeField, Range(2, 12)] private int boneCount = 5;
        [SerializeField, Min(0.1f)] private float height = 2f;
        [SerializeField, Min(0.01f)] private float radius = 0.25f;
        [SerializeField, Range(3, 32)] private int sides = 12;
        [SerializeField, Range(1, 8)] private int ringsPerBone = 4;

        [Header("Materials (lower half, upper half)")]
        [SerializeField] private Material lowerMaterial;
        [SerializeField] private Material upperMaterial;

        [Header("Animation")]
        [SerializeField] private float bendAngle = 35f;
        [SerializeField] private float bendSpeed = 3f;
        [SerializeField, Tooltip("Radius of the circle the rig runs around. 0 = stays in place.")]
        private float pathRadius = 3f;
        [SerializeField, Tooltip("Speed along the path in world units per second.")]
        private float pathSpeed = 4f;

        [SerializeField, Min(0f), Tooltip("Speed oscillates between Path Speed minus and plus this value (never below 0).")]
        private float speedVariation = 0f;

        [SerializeField, Min(0.1f), Tooltip("Seconds for one full speed oscillation.")]
        private float variationPeriod = 4f;

        private Transform[] _bones;
        private Mesh _mesh;
        private Vector3 _origin;
        private float _pathAngle;

        /// <summary>Current speed along the path in m/s (what a movement script would report).</summary>
        public float CurrentSpeed { get; private set; }

        private void Awake()
        {
            _origin = transform.position;
            Build();
        }

        private void OnDestroy()
        {
            AfterimageObjectUtility.SafeDestroy(_mesh);
            _mesh = null;
        }

        private void Update()
        {
            float t = Time.time;
            for (int i = 1; i < _bones.Length; i++)
            {
                float angle = Mathf.Sin(t * bendSpeed - i * 0.7f) * bendAngle;
                _bones[i].localRotation = Quaternion.Euler(0f, 0f, angle);
            }

            CurrentSpeed = Mathf.Max(0f, pathSpeed + Mathf.Sin(t * Mathf.PI * 2f / variationPeriod) * speedVariation);
            if (pathRadius > 0f)
            {
                _pathAngle += CurrentSpeed / pathRadius * Time.deltaTime;
                var offset = new Vector3(Mathf.Cos(_pathAngle), 0f, Mathf.Sin(_pathAngle)) * pathRadius;
                Vector3 tangent = new Vector3(-Mathf.Sin(_pathAngle), 0f, Mathf.Cos(_pathAngle));
                transform.SetPositionAndRotation(_origin + offset, Quaternion.LookRotation(tangent, Vector3.up));
            }
            else
            {
                CurrentSpeed = 0f;
            }
        }

        private void Build()
        {
            var smr = GetComponent<SkinnedMeshRenderer>();
            float segment = height / boneCount;

            _bones = new Transform[boneCount];
            Transform parent = transform;
            for (int b = 0; b < boneCount; b++)
            {
                var bone = new GameObject($"Bone{b}").transform;
                bone.SetParent(parent, false);
                bone.localPosition = b == 0 ? Vector3.zero : new Vector3(0f, segment, 0f);
                _bones[b] = bone;
                parent = bone;
            }

            int rings = boneCount * ringsPerBone + 1;
            var vertices = new Vector3[rings * sides];
            var normals = new Vector3[vertices.Length];
            var weights = new BoneWeight[vertices.Length];

            for (int r = 0; r < rings; r++)
            {
                float y = height * r / (rings - 1);
                float boneF = Mathf.Clamp(y / segment, 0f, boneCount - 1f);
                int b0 = Mathf.Min(Mathf.FloorToInt(boneF), boneCount - 1);
                int b1 = Mathf.Min(b0 + 1, boneCount - 1);
                float w1 = boneF - b0;

                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    int i = r * sides + s;
                    vertices[i] = n * radius + new Vector3(0f, y, 0f);
                    normals[i] = n;
                    weights[i] = new BoneWeight
                    {
                        boneIndex0 = b0, weight0 = 1f - w1,
                        boneIndex1 = b1, weight1 = w1,
                    };
                }
            }

            int quads = (rings - 1) * sides;
            int half = (rings - 1) / 2;
            var lower = new int[half * sides * 6];
            var upper = new int[(quads - half * sides) * 6];
            int li = 0, ui = 0;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = r * sides + s;
                    int b = r * sides + (s + 1) % sides;
                    int c = a + sides;
                    int d = b + sides;
                    int[] dst = r < half ? lower : upper;
                    ref int k = ref (r < half ? ref li : ref ui);
                    dst[k++] = a; dst[k++] = c; dst[k++] = b;
                    dst[k++] = b; dst[k++] = c; dst[k++] = d;
                }
            }

            _mesh = new Mesh { name = "Procedural Test Rig Mesh", hideFlags = HideFlags.DontSave };
            _mesh.vertices = vertices;
            _mesh.normals = normals;
            _mesh.boneWeights = weights;
            _mesh.subMeshCount = 2;
            _mesh.SetTriangles(lower, 0);
            _mesh.SetTriangles(upper, 1);

            Matrix4x4 rendererToWorld = transform.localToWorldMatrix;
            var bindposes = new Matrix4x4[boneCount];
            for (int b = 0; b < boneCount; b++)
            {
                bindposes[b] = _bones[b].worldToLocalMatrix * rendererToWorld;
            }

            _mesh.bindposes = bindposes;
            _mesh.RecalculateBounds();

            smr.bones = _bones;
            smr.rootBone = _bones[0];
            smr.sharedMesh = _mesh;
            smr.sharedMaterials = new[] { lowerMaterial, upperMaterial };
            smr.updateWhenOffscreen = true;
        }
    }
}
