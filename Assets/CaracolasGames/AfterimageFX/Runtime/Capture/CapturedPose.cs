using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// A captured pose: the baked mesh plus the world transform needed to draw it
    /// independently of the character. The mesh is NOT owned by this struct; it belongs
    /// to whoever passed it to <see cref="SkinnedPoseCapture.TryCapture"/>.
    /// </summary>
    public readonly struct CapturedPose
    {
        /// <summary>The mesh that received the baked vertices (owned by the caller).</summary>
        public readonly Mesh Mesh;

        /// <summary>World position of the renderer at capture time.</summary>
        public readonly Vector3 Position;

        /// <summary>World rotation of the renderer at capture time.</summary>
        public readonly Quaternion Rotation;

        /// <summary>
        /// Scale to apply when drawing: <see cref="Vector3.one"/> if the scale was baked
        /// into the vertices, otherwise the renderer's lossy scale.
        /// </summary>
        public readonly Vector3 Scale;

        /// <summary>Number of submeshes in the baked mesh (equals the source mesh's count).</summary>
        public readonly int SubMeshCount;

        public CapturedPose(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale, int subMeshCount)
        {
            Mesh = mesh;
            Position = position;
            Rotation = rotation;
            Scale = scale;
            SubMeshCount = subMeshCount;
        }

        /// <summary>True when the pose holds a mesh (i.e. came from a successful capture).</summary>
        public bool IsValid => Mesh != null;

        /// <summary>Matrix that maps the baked mesh to world space.</summary>
        public Matrix4x4 LocalToWorld => Matrix4x4.TRS(Position, Rotation, Scale);
    }
}
