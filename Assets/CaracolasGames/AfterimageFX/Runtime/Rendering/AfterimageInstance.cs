using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// One ghost silhouette: an independent GameObject that draws a frozen copy of a captured pose
    /// with a <see cref="MeshFilter"/> and <see cref="MeshRenderer"/>. It never copies the character,
    /// its Animator or its bones; it only holds the baked mesh.
    /// </summary>
    /// <remarks>
    /// <para>Hierarchy: the component lives on a root GameObject; the mesh is drawn by a child
    /// ("piece") that receives the captured world pose. Keeping the root separate leaves room for
    /// several pieces (one per character renderer) in a later phase.</para>
    /// <para>Ownership: the instance owns exactly one mesh, created in Awake and destroyed in
    /// OnDestroy. Destroying the instance's GameObject (directly, or by unloading its scene)
    /// therefore releases the mesh as well. Materials are never instanced: the renderer only holds
    /// references to shared materials.</para>
    /// <para>Create instances with <see cref="Create"/> so the root is active and unparented.
    /// An instance created under an inactive parent never runs Awake/OnDestroy and would leak its mesh.</para>
    /// <para>[ExecuteAlways] makes Awake/OnDestroy run in Edit Mode too, so the mesh is also released
    /// when an instance is created and destroyed outside Play Mode (editor previews, EditMode tests).</para>
    /// </remarks>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("")] // created from code only
    public sealed class AfterimageInstance : MonoBehaviour
    {
        private const string PieceName = "Ghost Piece";

        private Transform _piece;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _mesh;
        private readonly List<Material> _materials = new List<Material>(4); // reused, no per-capture allocation

        /// <summary>The mesh owned by this instance. Valid until the instance is destroyed.</summary>
        public Mesh Mesh => _mesh;

        /// <summary>The renderer that draws the ghost. Fade (Phase 4) drives it with a MaterialPropertyBlock.</summary>
        public MeshRenderer Renderer => _meshRenderer;

        /// <summary>Transform that holds the captured world pose.</summary>
        public Transform Piece => _piece;

        /// <summary>True while a captured pose is being shown.</summary>
        public bool IsVisible => _meshRenderer != null && _meshRenderer.enabled;

        /// <summary>
        /// Create an active, unparented, hidden instance. Destroy its GameObject to release it.
        /// </summary>
        public static AfterimageInstance Create(string name = "Afterimage")
        {
            var go = new GameObject(string.IsNullOrEmpty(name) ? "Afterimage" : name);
            if (!Application.isPlaying)
            {
                // Never let an editor-time ghost be saved into a scene.
                go.hideFlags = HideFlags.DontSave;
            }

            return go.AddComponent<AfterimageInstance>(); // Awake builds the piece and the mesh
        }

        private void Awake()
        {
            EnsureBuilt();
        }

        private void OnDestroy()
        {
            AfterimageObjectUtility.SafeDestroy(_mesh);
            _mesh = null;
        }

        /// <summary>
        /// Capture the current pose of <paramref name="source"/> and show it.
        /// </summary>
        /// <param name="source">Character renderer to copy. It is only read.</param>
        /// <param name="overrideMaterial">
        /// Material for every submesh. When null the source renderer's shared materials are kept
        /// as they are (same array, same order); fade then depends on those shaders.
        /// </param>
        /// <param name="options">Capture options.</param>
        /// <returns>
        /// The capture result. On failure the instance is hidden and its mesh keeps the previous data.
        /// </returns>
        public CaptureStatus CaptureFrom(SkinnedMeshRenderer source, Material overrideMaterial, in CaptureOptions options)
        {
            EnsureBuilt();

            CaptureStatus status = SkinnedPoseCapture.TryCapture(source, _mesh, options, out CapturedPose pose);
            if (status != CaptureStatus.Success)
            {
                Hide();
                return status;
            }

            ApplyPose(pose);
            _piece.gameObject.layer = source.gameObject.layer;
            FillMaterials(source, overrideMaterial, pose.SubMeshCount);
            _meshRenderer.SetSharedMaterials(_materials);
            _meshRenderer.enabled = true;
            return CaptureStatus.Success;
        }

        /// <summary>Capture with <see cref="CaptureOptions.Default"/>.</summary>
        public CaptureStatus CaptureFrom(SkinnedMeshRenderer source, Material overrideMaterial)
        {
            return CaptureFrom(source, overrideMaterial, CaptureOptions.Default);
        }

        /// <summary>Stop drawing the ghost. The mesh and GameObject are kept for reuse.</summary>
        public void Hide()
        {
            if (_meshRenderer != null)
            {
                _meshRenderer.enabled = false;
            }
        }

        private void ApplyPose(in CapturedPose pose)
        {
            // Position and rotation are set in world space, so the root may live anywhere.
            // Scale is compensated for an axis-aligned scaled root; keep the root unscaled to avoid skew.
            _piece.SetPositionAndRotation(pose.Position, pose.Rotation);

            Vector3 rootScale = transform.lossyScale;
            _piece.localScale = new Vector3(
                SafeDivide(pose.Scale.x, rootScale.x),
                SafeDivide(pose.Scale.y, rootScale.y),
                SafeDivide(pose.Scale.z, rootScale.z));
        }

        private static float SafeDivide(float value, float divisor)
        {
            return Mathf.Abs(divisor) > 1e-6f ? value / divisor : value;
        }

        private void FillMaterials(SkinnedMeshRenderer source, Material overrideMaterial, int subMeshCount)
        {
            if (overrideMaterial == null)
            {
                source.GetSharedMaterials(_materials);
                return;
            }

            _materials.Clear();
            int count = Mathf.Max(1, subMeshCount);
            for (int i = 0; i < count; i++)
            {
                _materials.Add(overrideMaterial);
            }
        }

        private void EnsureBuilt()
        {
            if (_piece == null)
            {
                var pieceGo = new GameObject(PieceName) { hideFlags = gameObject.hideFlags };
                _piece = pieceGo.transform;
                _piece.SetParent(transform, false);

                _meshFilter = pieceGo.AddComponent<MeshFilter>();
                _meshRenderer = pieceGo.AddComponent<MeshRenderer>();
                _meshRenderer.enabled = false;
                _meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _meshRenderer.receiveShadows = false;
                _meshRenderer.lightProbeUsage = LightProbeUsage.Off;
                _meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                _meshRenderer.allowOcclusionWhenDynamic = false;
            }

            if (_mesh == null)
            {
                _mesh = AfterimageObjectUtility.CreateOwnedMesh(name + " Mesh");
            }

            _meshFilter.sharedMesh = _mesh;
        }
    }
}
