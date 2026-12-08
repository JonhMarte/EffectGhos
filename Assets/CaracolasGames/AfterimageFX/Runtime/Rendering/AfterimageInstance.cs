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
        private AfterimageFadeSettings _fade;
        private float _startTime;

        // Scratch block shared by every instance (main thread only). SetPropertyBlock copies its
        // values, so one block serves all renderers without per-ghost allocations or material instances.
        private static MaterialPropertyBlock s_Block;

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
        /// <param name="placement">Offset and scale relative to the captured pose.</param>
        /// <returns>
        /// The capture result. On failure the instance is hidden and its mesh keeps the previous data.
        /// </returns>
        public CaptureStatus CaptureFrom(
            SkinnedMeshRenderer source,
            Material overrideMaterial,
            in CaptureOptions options,
            in AfterimagePlacement placement)
        {
            EnsureBuilt();

            CaptureStatus status = SkinnedPoseCapture.TryCapture(source, _mesh, options, out CapturedPose pose);
            if (status != CaptureStatus.Success)
            {
                Hide();
                return status;
            }

            ApplyPose(pose, placement);
            _piece.gameObject.layer = source.gameObject.layer;
            FillMaterials(source, overrideMaterial, pose.SubMeshCount);
            _meshRenderer.SetSharedMaterials(_materials);
            _meshRenderer.enabled = true;
            return CaptureStatus.Success;
        }

        /// <summary>Capture without offset or extra scale.</summary>
        public CaptureStatus CaptureFrom(SkinnedMeshRenderer source, Material overrideMaterial, in CaptureOptions options)
        {
            return CaptureFrom(source, overrideMaterial, options, AfterimagePlacement.Identity);
        }

        /// <summary>Capture with <see cref="CaptureOptions.Default"/> and no offset.</summary>
        public CaptureStatus CaptureFrom(SkinnedMeshRenderer source, Material overrideMaterial)
        {
            return CaptureFrom(source, overrideMaterial, CaptureOptions.Default, AfterimagePlacement.Identity);
        }

        /// <summary>
        /// Start the fade of the captured pose, timed with the settings' own clock.
        /// </summary>
        /// <returns>False (and the ghost hidden) if nothing was captured or the duration is 0.</returns>
        public bool Begin(in AfterimageFadeSettings settings)
        {
            return Begin(settings, settings.Now);
        }

        /// <summary>
        /// Start the fade of the captured pose at <paramref name="startTime"/>. Subsequent
        /// <see cref="Tick(float)"/> calls must use the same clock.
        /// </summary>
        /// <returns>False (and the ghost hidden) if nothing was captured or the duration is 0.</returns>
        public bool Begin(in AfterimageFadeSettings settings, float startTime)
        {
            if (!IsVisible || settings.Duration <= 0f)
            {
                Hide();
                return false;
            }

            _fade = settings;
            _startTime = startTime;
            IsPlaying = true;
            ApplyColor(_fade.Evaluate(0f));
            return true;
        }

        /// <summary>Advance the fade using the settings' own clock.</summary>
        public bool Tick()
        {
            return Tick(_fade.Now);
        }

        /// <summary>
        /// Advance the fade to <paramref name="now"/>. When the life is over the ghost is hidden.
        /// </summary>
        /// <returns>True while the ghost is still alive.</returns>
        public bool Tick(float now)
        {
            if (!IsPlaying)
            {
                return false;
            }

            float age = (now - _startTime) / _fade.Duration;
            if (age >= 1f)
            {
                Hide();
                return false;
            }

            ApplyColor(_fade.Evaluate(age)); // Evaluate clamps negative ages to 0
            return true;
        }

        /// <summary>True between a successful <see cref="Begin(in AfterimageFadeSettings, float)"/> and the end of the fade.</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>Color last written to <c>_GhostColor</c> (alpha = current opacity).</summary>
        public Color CurrentColor { get; private set; }

        /// <summary>
        /// Stop drawing the ghost and end its fade. The mesh and GameObject are kept for reuse.
        /// The per-renderer property block is cleared so a reused ghost starts clean.
        /// </summary>
        public void Hide()
        {
            IsPlaying = false;
            if (_meshRenderer != null)
            {
                _meshRenderer.enabled = false;
                _meshRenderer.SetPropertyBlock(null);
            }
        }

        private void ApplyColor(Color color)
        {
            CurrentColor = color;
            s_Block ??= new MaterialPropertyBlock();
            s_Block.Clear();
            s_Block.SetColor(AfterimageShaderProperties.GhostColor, color);
            _meshRenderer.SetPropertyBlock(s_Block); // copies the values; the block can be reused
        }

        private void ApplyPose(in CapturedPose pose, in AfterimagePlacement placement)
        {
            // Position and rotation are set in world space, so the root may live anywhere.
            // Scale is compensated for an axis-aligned scaled root; keep the root unscaled to avoid skew.
            _piece.SetPositionAndRotation(placement.Apply(pose.Position, pose.Rotation), pose.Rotation);

            float extra = placement.Scale > 0f ? placement.Scale : 1f; // default(AfterimagePlacement) has Scale 0

            Vector3 rootScale = transform.lossyScale;
            _piece.localScale = new Vector3(
                SafeDivide(pose.Scale.x * extra, rootScale.x),
                SafeDivide(pose.Scale.y * extra, rootScale.y),
                SafeDivide(pose.Scale.z * extra, rootScale.z));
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
