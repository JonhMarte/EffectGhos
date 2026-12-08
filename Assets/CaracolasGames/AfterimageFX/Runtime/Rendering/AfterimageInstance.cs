using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// One ghost: an independent GameObject that draws a frozen copy of a captured pose. A ghost can
    /// hold several pieces (one per character renderer: body, clothes, hair, armour, accessories)
    /// that are captured, faded, hidden and destroyed together as one logical instance.
    /// It never copies the character, its Animator or its bones; it only holds baked meshes.
    /// </summary>
    /// <remarks>
    /// <para><b>Hierarchy:</b> the component lives on a root GameObject that is placed at the pose of the
    /// first captured renderer (the pivot). Each piece is a child with a MeshFilter and MeshRenderer that
    /// keeps its renderer's pose relative to the pivot, so offset and scale move and scale the whole
    /// silhouette around one point and the pieces never drift apart.</para>
    /// <para><b>Ownership:</b> the instance owns one mesh per piece, created when the piece is created and
    /// destroyed in OnDestroy. Destroying the instance's GameObject (directly, or by unloading its scene)
    /// releases every mesh. Pieces are created on demand and kept for reuse; unused pieces are hidden.
    /// Static MeshRenderer pieces draw a reference to the source's shared mesh instead: it is never copied,
    /// modified or destroyed by the ghost, and the reference is dropped when the piece is hidden.
    /// Materials are never instanced: renderers only hold references to shared materials.</para>
    /// <para>Create instances with <see cref="Create"/> so the root is active and unparented.
    /// An instance created under an inactive parent never runs Awake/OnDestroy and would leak its meshes.</para>
    /// <para>[ExecuteAlways] makes Awake/OnDestroy run in Edit Mode too, so meshes are also released
    /// when an instance is created and destroyed outside Play Mode (editor previews, EditMode tests).</para>
    /// </remarks>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("")] // created from code only
    public sealed class AfterimageInstance : MonoBehaviour
    {
        private const string PieceName = "Ghost Piece";

        private sealed class GhostPiece
        {
            public Transform Transform;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public CapturedPose Pose;
        }

        private readonly List<GhostPiece> _pieces = new List<GhostPiece>(1);
        private int _visiblePieces;
        private AfterimageFadeSettings _fade;
        private float _startTime;

        // Scratch objects shared by every instance (main thread only). SetPropertyBlock and
        // SetSharedMaterials copy their input, so one of each serves all renderers without per-ghost
        // allocations or material instances.
        private static MaterialPropertyBlock s_Block;
        private static readonly List<Material> s_Materials = new List<Material>(8);

        /// <summary>Mesh of the first piece. Valid until the instance is destroyed.</summary>
        public Mesh Mesh => PieceAt(0).Mesh;

        /// <summary>Renderer of the first piece.</summary>
        public MeshRenderer Renderer => PieceAt(0).Renderer;

        /// <summary>Transform of the first piece (holds the captured world pose).</summary>
        public Transform Piece => PieceAt(0).Transform;

        /// <summary>Number of pieces shown by the last successful capture (0 when hidden).</summary>
        public int VisiblePieceCount => _visiblePieces;

        /// <summary>Number of pieces created so far (visible or kept for reuse).</summary>
        public int PieceCapacity => _pieces.Count;

        /// <summary>True while a captured pose is being shown.</summary>
        public bool IsVisible => _visiblePieces > 0;

        /// <summary>Renderer of piece <paramref name="index"/> (0..PieceCapacity-1).</summary>
        public MeshRenderer GetPieceRenderer(int index) => _pieces[index].Renderer;

        /// <summary>
        /// Mesh drawn by piece <paramref name="index"/> (0..PieceCapacity-1): the ghost's own baked mesh for a
        /// skinned source, or the source's shared mesh (not owned) for a static one.
        /// </summary>
        public Mesh GetPieceMesh(int index) => _pieces[index].Filter.sharedMesh;

        /// <summary>True when piece <paramref name="index"/> draws a mesh owned by this ghost (skinned or unused).</summary>
        public bool OwnsPieceMesh(int index) => _pieces[index].Filter.sharedMesh == _pieces[index].Mesh;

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

            return go.AddComponent<AfterimageInstance>(); // Awake builds the first piece
        }

        private void Awake()
        {
            PieceAt(0);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _pieces.Count; i++)
            {
                AfterimageObjectUtility.SafeDestroy(_pieces[i].Mesh);
                _pieces[i].Mesh = null;
            }

            _visiblePieces = 0;
        }

        /// <summary>
        /// Create pieces up front so later captures of up to <paramref name="count"/> renderers allocate nothing.
        /// </summary>
        public void ReservePieces(int count)
        {
            if (count > 0)
            {
                PieceAt(count - 1);
            }
        }

        // ---- capture: one renderer -------------------------------------------------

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
            GhostPiece piece = PieceAt(0);
            CaptureStatus status = SkinnedPoseCapture.TryCapture(source, piece.Mesh, options, out piece.Pose);
            if (status != CaptureStatus.Success)
            {
                Hide();
                return status;
            }

            piece.Filter.sharedMesh = piece.Mesh;

            PrepareMaterials(piece, source, overrideMaterial);
            PlacePieces(1, placement);
            SetVisiblePieces(1);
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

        // ---- capture: several renderers --------------------------------------------

        /// <summary>
        /// Capture every usable renderer in <paramref name="sources"/> into one ghost, in list order.
        /// Null, destroyed, disabled (unless allowed by <paramref name="options"/>), inactive, mesh-less and
        /// duplicate entries are skipped. The first captured renderer is the pivot for offset and scale.
        /// </summary>
        /// <param name="sources">Character renderers to copy. They are only read.</param>
        /// <param name="overrideMaterial">Material for every submesh of every piece, or null to keep each renderer's own materials.</param>
        /// <param name="options">Capture options, applied to every renderer.</param>
        /// <param name="placement">Offset and scale of the whole silhouette around the pivot.</param>
        /// <param name="capturedPieces">Number of renderers captured.</param>
        /// <returns><see cref="CaptureStatus.Success"/> if at least one renderer was captured;
        /// otherwise <see cref="CaptureStatus.NoSources"/> and the instance is hidden.</returns>
        public CaptureStatus CaptureFrom(
            IReadOnlyList<SkinnedMeshRenderer> sources,
            Material overrideMaterial,
            in CaptureOptions options,
            in AfterimagePlacement placement,
            out int capturedPieces)
        {
            return CaptureFrom(sources, null, overrideMaterial, options, placement, out capturedPieces);
        }

        /// <summary>
        /// Capture skinned renderers and static <see cref="MeshRenderer"/>s into one ghost: skinned ones first,
        /// in list order, then static ones. Skinned renderers are baked into meshes owned by the ghost;
        /// static renderers are drawn with a <b>reference</b> to their MeshFilter's shared mesh (never copied,
        /// modified or destroyed, see <see cref="StaticPoseCapture"/>). Unusable and duplicate entries are
        /// skipped; the first captured renderer is the pivot for offset and scale.
        /// </summary>
        /// <param name="skinned">Skinned renderers to copy (may be null).</param>
        /// <param name="statics">Static renderers to copy (may be null).</param>
        /// <param name="overrideMaterial">Material for every submesh of every piece, or null to keep each renderer's own materials.</param>
        /// <param name="options">Capture options (<see cref="CaptureOptions.BakeScaleIntoVertices"/> and
        /// <see cref="CaptureOptions.RecalculateBounds"/> only affect skinned renderers).</param>
        /// <param name="placement">Offset and scale of the whole silhouette around the pivot.</param>
        /// <param name="capturedPieces">Number of renderers captured.</param>
        /// <returns><see cref="CaptureStatus.Success"/> if at least one renderer was captured;
        /// otherwise <see cref="CaptureStatus.NoSources"/> and the instance is hidden.</returns>
        public CaptureStatus CaptureFrom(
            IReadOnlyList<SkinnedMeshRenderer> skinned,
            IReadOnlyList<MeshRenderer> statics,
            Material overrideMaterial,
            in CaptureOptions options,
            in AfterimagePlacement placement,
            out int capturedPieces)
        {
            capturedPieces = 0;
            if (skinned != null)
            {
                for (int i = 0; i < skinned.Count; i++)
                {
                    SkinnedMeshRenderer source = skinned[i];
                    if (source == null || IsDuplicate(skinned, i))
                    {
                        continue;
                    }

                    GhostPiece piece = PieceAt(capturedPieces);
                    if (SkinnedPoseCapture.TryCapture(source, piece.Mesh, options, out piece.Pose) != CaptureStatus.Success)
                    {
                        continue; // excluded (disabled, inactive, no mesh…); the next source reuses this piece
                    }

                    piece.Filter.sharedMesh = piece.Mesh;
                    PrepareMaterials(piece, source, overrideMaterial);
                    capturedPieces++;
                }
            }

            if (statics != null)
            {
                for (int i = 0; i < statics.Count; i++)
                {
                    MeshRenderer source = statics[i];
                    if (source == null || IsDuplicate(statics, i) || IsOwnPiece(source))
                    {
                        continue;
                    }

                    GhostPiece piece = PieceAt(capturedPieces);
                    if (StaticPoseCapture.TryCapture(source, options, out piece.Pose) != CaptureStatus.Success)
                    {
                        continue;
                    }

                    piece.Filter.sharedMesh = piece.Pose.Mesh; // reference, not owned
                    PrepareMaterials(piece, source, overrideMaterial);
                    capturedPieces++;
                }
            }

            if (capturedPieces == 0)
            {
                Hide();
                return CaptureStatus.NoSources;
            }

            PlacePieces(capturedPieces, placement);
            SetVisiblePieces(capturedPieces);
            return CaptureStatus.Success;
        }

        /// <summary>Several renderers, no offset or extra scale.</summary>
        public CaptureStatus CaptureFrom(IReadOnlyList<SkinnedMeshRenderer> sources, Material overrideMaterial, out int capturedPieces)
        {
            return CaptureFrom(sources, overrideMaterial, CaptureOptions.Default, AfterimagePlacement.Identity, out capturedPieces);
        }

        // ---- fade ------------------------------------------------------------------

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
        /// Every piece always shows the same opacity.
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
        /// Stop drawing every piece and end the fade. Meshes and GameObjects are kept for reuse.
        /// Property blocks are cleared so a reused ghost starts clean.
        /// </summary>
        public void Hide()
        {
            IsPlaying = false;
            SetVisiblePieces(0);
        }

        // ---- internals -------------------------------------------------------------

        /// <summary>A ghost must never capture its own pieces (e.g. a static list built with GetComponentsInChildren).</summary>
        private bool IsOwnPiece(Renderer source)
        {
            return source.transform.IsChildOf(transform);
        }

        private static bool IsDuplicate<T>(IReadOnlyList<T> sources, int index) where T : Renderer
        {
            T s = sources[index];
            for (int j = 0; j < index; j++)
            {
                if (sources[j] == s)
                {
                    return true;
                }
            }

            return false;
        }

        private static void PrepareMaterials(GhostPiece piece, Renderer source, Material overrideMaterial)
        {
            piece.Transform.gameObject.layer = source.gameObject.layer;

            if (overrideMaterial == null)
            {
                source.GetSharedMaterials(s_Materials);
            }
            else
            {
                s_Materials.Clear();
                int count = Mathf.Max(1, piece.Pose.SubMeshCount);
                for (int i = 0; i < count; i++)
                {
                    s_Materials.Add(overrideMaterial);
                }
            }

            piece.Renderer.SetSharedMaterials(s_Materials); // copies the list
            s_Materials.Clear(); // do not keep references to user materials alive
        }

        /// <summary>
        /// Put the root at the pivot (first piece, plus offset, scaled by placement) and every piece at its
        /// pose relative to the pivot.
        /// </summary>
        private void PlacePieces(int count, in AfterimagePlacement placement)
        {
            CapturedPose pivot = _pieces[0].Pose;
            Quaternion inverse = Quaternion.Inverse(pivot.Rotation);
            float extra = placement.Scale > 0f ? placement.Scale : 1f; // default(AfterimagePlacement) has Scale 0

            Transform root = transform;
            root.SetPositionAndRotation(placement.Apply(pivot.Position, pivot.Rotation), pivot.Rotation);

            // Compensate a scaled parent (e.g. a scaled container) so the ghost keeps world size.
            Vector3 parentScale = root.parent != null ? root.parent.lossyScale : Vector3.one;
            root.localScale = new Vector3(
                SafeDivide(extra, parentScale.x),
                SafeDivide(extra, parentScale.y),
                SafeDivide(extra, parentScale.z));

            for (int i = 0; i < count; i++)
            {
                GhostPiece piece = _pieces[i];
                piece.Transform.localPosition = inverse * (piece.Pose.Position - pivot.Position);
                piece.Transform.localRotation = inverse * piece.Pose.Rotation;
                piece.Transform.localScale = piece.Pose.Scale;
            }
        }

        private void SetVisiblePieces(int count)
        {
            for (int i = 0; i < _pieces.Count; i++)
            {
                MeshRenderer r = _pieces[i].Renderer;
                if (r == null)
                {
                    continue;
                }

                bool visible = i < count;
                if (!visible)
                {
                    _pieces[i].Filter.sharedMesh = _pieces[i].Mesh; // drop references to static source meshes
                }

                if (!visible || !r.enabled)
                {
                    r.SetPropertyBlock(null);
                }

                r.enabled = visible;
            }

            _visiblePieces = count;
        }

        private void ApplyColor(Color color)
        {
            CurrentColor = color;
            s_Block ??= new MaterialPropertyBlock();
            s_Block.Clear();
            s_Block.SetColor(AfterimageShaderProperties.GhostColor, color);
            for (int i = 0; i < _visiblePieces; i++)
            {
                _pieces[i].Renderer.SetPropertyBlock(s_Block); // copies the values; the block can be reused
            }
        }

        private static float SafeDivide(float value, float divisor)
        {
            return Mathf.Abs(divisor) > 1e-6f ? value / divisor : value;
        }

        /// <summary>Piece at <paramref name="index"/>, creating it (and any before it) if needed.</summary>
        private GhostPiece PieceAt(int index)
        {
            while (_pieces.Count <= index)
            {
                _pieces.Add(CreatePiece(_pieces.Count));
            }

            GhostPiece piece = _pieces[index];
            if (piece.Mesh == null)
            {
                piece.Mesh = AfterimageObjectUtility.CreateOwnedMesh($"{name} Mesh {index}");
                piece.Filter.sharedMesh = piece.Mesh;
            }

            return piece;
        }

        private GhostPiece CreatePiece(int index)
        {
            var pieceGo = new GameObject(index == 0 ? PieceName : $"{PieceName} {index}") { hideFlags = gameObject.hideFlags };
            Transform t = pieceGo.transform;
            t.SetParent(transform, false);

            var piece = new GhostPiece
            {
                Transform = t,
                Filter = pieceGo.AddComponent<MeshFilter>(),
                Renderer = pieceGo.AddComponent<MeshRenderer>(),
            };

            MeshRenderer r = piece.Renderer;
            r.enabled = false;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.allowOcclusionWhenDynamic = false;
            return piece;
        }
    }
}
