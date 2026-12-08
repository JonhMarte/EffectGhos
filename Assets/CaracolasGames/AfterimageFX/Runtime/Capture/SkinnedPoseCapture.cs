using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Captures the current pose of a <see cref="SkinnedMeshRenderer"/> into a caller-owned mesh
    /// using <see cref="SkinnedMeshRenderer.BakeMesh(Mesh, bool)"/>.
    /// </summary>
    /// <remarks>
    /// <para>Ownership: this class never creates or destroys meshes. The caller supplies the
    /// target mesh, keeps ownership of it and must destroy it when done
    /// (see <see cref="AfterimageObjectUtility.CreateOwnedMesh"/>). Reusing the same target
    /// for a new capture overwrites the previous pose.</para>
    /// <para>Space: BakeMesh writes vertices in the renderer's own local space, whatever
    /// <see cref="SkinnedMeshRenderer.rootBone"/> is (rootBone only drives the renderer bounds).
    /// The returned pose therefore uses the renderer's Transform.</para>
    /// <para>Submeshes and blend shapes: the baked mesh keeps the source submesh layout, and
    /// current blend shape weights are applied to the vertices.</para>
    /// </remarks>
    public static class SkinnedPoseCapture
    {
        /// <summary>Capture with <see cref="CaptureOptions.Default"/>.</summary>
        public static CaptureStatus TryCapture(SkinnedMeshRenderer renderer, Mesh target, out CapturedPose pose)
        {
            return TryCapture(renderer, target, CaptureOptions.Default, out pose);
        }

        /// <summary>
        /// Bake the renderer's current pose into <paramref name="target"/>.
        /// On failure <paramref name="target"/> is not modified and <paramref name="pose"/> is default.
        /// </summary>
        public static CaptureStatus TryCapture(
            SkinnedMeshRenderer renderer,
            Mesh target,
            in CaptureOptions options,
            out CapturedPose pose)
        {
            pose = default;

            CaptureStatus status = Validate(renderer, target, options);
            if (status != CaptureStatus.Success)
            {
                return status;
            }

            // Verified by tests (Unity 6000.2): useScale: true bakes vertices WITHOUT the Transform scale
            // (true local space, to be drawn with the lossy scale); useScale: false bakes the scale in.
            renderer.BakeMesh(target, useScale: !options.BakeScaleIntoVertices);

            if (options.RecalculateBounds)
            {
                target.RecalculateBounds();
            }

            Transform t = renderer.transform;
            Vector3 scale = options.BakeScaleIntoVertices ? Vector3.one : t.lossyScale;
            pose = new CapturedPose(target, t.position, t.rotation, scale, target.subMeshCount);
            return CaptureStatus.Success;
        }

        /// <summary>Check whether a capture would succeed, without baking anything.</summary>
        public static CaptureStatus Validate(SkinnedMeshRenderer renderer, Mesh target, in CaptureOptions options)
        {
            // Unity's overloaded == also catches destroyed objects.
            if (renderer == null)
            {
                return CaptureStatus.NullRenderer;
            }

            if (target == null)
            {
                return CaptureStatus.NullTargetMesh;
            }

            if (!renderer.gameObject.activeInHierarchy)
            {
                return CaptureStatus.GameObjectInactive;
            }

            if (!renderer.enabled && !options.AllowDisabledRenderer)
            {
                return CaptureStatus.RendererDisabled;
            }

            Mesh source = renderer.sharedMesh;
            if (source == null)
            {
                return CaptureStatus.MissingSourceMesh;
            }

            if (ReferenceEquals(source, target))
            {
                return CaptureStatus.TargetIsSourceMesh;
            }

            if (source.vertexCount == 0)
            {
                return CaptureStatus.EmptySourceMesh;
            }

            return CaptureStatus.Success;
        }
    }
}
