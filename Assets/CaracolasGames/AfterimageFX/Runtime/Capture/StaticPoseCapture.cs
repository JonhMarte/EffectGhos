using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Captures the pose of a static <see cref="MeshRenderer"/> + <see cref="MeshFilter"/> (a weapon, a
    /// helmet, a rigid prop attached to a bone…). Separate from <see cref="SkinnedPoseCapture"/>: nothing is
    /// baked, because a static mesh has no pose of its own; only its Transform is recorded.
    /// </summary>
    /// <remarks>
    /// <para><b>Reference, not copy:</b> the returned pose points at the source's
    /// <see cref="MeshFilter.sharedMesh"/>. The mesh is never duplicated, modified or destroyed, and
    /// <see cref="MeshFilter.mesh"/> (which would instantiate a copy) is never touched. The ghost draws the
    /// same mesh asset the character uses, which also works for meshes without Read/Write enabled.</para>
    /// <para><b>Consequence:</b> the user (or the asset database) owns the mesh. If a script changes that
    /// mesh's vertices later, ghosts already on screen show the change; if the mesh is destroyed, those
    /// ghosts draw nothing. For rigid parts this is the expected case.</para>
    /// </remarks>
    public static class StaticPoseCapture
    {
        /// <summary>
        /// Record the renderer's mesh and world Transform.
        /// On failure <paramref name="pose"/> is default.
        /// </summary>
        /// <param name="renderer">Renderer to read. Its GameObject needs a MeshFilter with a mesh.</param>
        /// <param name="options">Only <see cref="CaptureOptions.AllowDisabledRenderer"/> applies.</param>
        /// <param name="pose">Pose whose <see cref="CapturedPose.Mesh"/> is the source's shared mesh (not owned).</param>
        public static CaptureStatus TryCapture(MeshRenderer renderer, in CaptureOptions options, out CapturedPose pose)
        {
            pose = default;
            CaptureStatus status = Validate(renderer, options, out Mesh mesh);
            if (status != CaptureStatus.Success)
            {
                return status;
            }

            Transform t = renderer.transform;
            pose = new CapturedPose(mesh, t.position, t.rotation, t.lossyScale, mesh.subMeshCount);
            return CaptureStatus.Success;
        }

        /// <summary>Check whether a capture would succeed.</summary>
        public static CaptureStatus Validate(MeshRenderer renderer, in CaptureOptions options)
        {
            return Validate(renderer, options, out _);
        }

        private static CaptureStatus Validate(MeshRenderer renderer, in CaptureOptions options, out Mesh mesh)
        {
            mesh = null;
            if (renderer == null)
            {
                return CaptureStatus.NullRenderer;
            }

            if (!renderer.gameObject.activeInHierarchy)
            {
                return CaptureStatus.GameObjectInactive;
            }

            if (!renderer.enabled && !options.AllowDisabledRenderer)
            {
                return CaptureStatus.RendererDisabled;
            }

            // TryGetComponent does not allocate when the component is missing.
            if (!renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
            {
                return CaptureStatus.MissingSourceMesh;
            }

            mesh = filter.sharedMesh;
            if (mesh.vertexCount == 0)
            {
                mesh = null;
                return CaptureStatus.EmptySourceMesh;
            }

            return CaptureStatus.Success;
        }
    }
}
