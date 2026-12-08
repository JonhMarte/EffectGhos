using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>Space in which <see cref="AfterimagePlacement.Offset"/> is expressed.</summary>
    public enum AfterimageOffsetSpace
    {
        /// <summary>World axes (e.g. always 0.1 m up).</summary>
        World = 0,

        /// <summary>The captured renderer's rotation (e.g. always slightly behind the character).</summary>
        Local = 1,
    }

    /// <summary>
    /// Where a ghost is drawn relative to its captured pose. Scale is applied around the
    /// renderer's pivot (usually the character's feet or hips).
    /// </summary>
    public readonly struct AfterimagePlacement
    {
        /// <summary>Displacement from the captured position, in metres.</summary>
        public readonly Vector3 Offset;

        /// <summary>Axes in which <see cref="Offset"/> is measured.</summary>
        public readonly AfterimageOffsetSpace OffsetSpace;

        /// <summary>Uniform scale multiplier (values ≤ 0 fall back to 1).</summary>
        public readonly float Scale;

        public AfterimagePlacement(Vector3 offset, AfterimageOffsetSpace offsetSpace, float scale)
        {
            Offset = offset;
            OffsetSpace = offsetSpace;
            Scale = scale > 0f && !float.IsNaN(scale) ? scale : 1f;
        }

        /// <summary>No offset, unit scale.</summary>
        public static AfterimagePlacement Identity => new AfterimagePlacement(Vector3.zero, AfterimageOffsetSpace.World, 1f);

        /// <summary>World position of the ghost for a pose captured at <paramref name="position"/>/<paramref name="rotation"/>.</summary>
        public Vector3 Apply(Vector3 position, Quaternion rotation)
        {
            return position + (OffsetSpace == AfterimageOffsetSpace.Local ? rotation * Offset : Offset);
        }
    }
}
