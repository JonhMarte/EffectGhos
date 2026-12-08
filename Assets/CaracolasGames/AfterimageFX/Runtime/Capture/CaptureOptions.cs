namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Options for <see cref="SkinnedPoseCapture"/>. <see cref="Default"/> equals
    /// <c>default(CaptureOptions)</c>: every flag off.
    /// </summary>
    public readonly struct CaptureOptions
    {
        /// <summary>
        /// When true the renderer's Transform scale is baked into the vertices and the
        /// resulting pose uses a unit scale. When false the vertices are baked at unit scale
        /// and the pose carries the renderer's lossy scale instead. Both place the ghost in the
        /// same world position for uniform and axis-aligned scales.
        /// </summary>
        public readonly bool BakeScaleIntoVertices;

        /// <summary>
        /// Recalculate the target mesh bounds after baking. Costs one pass over the vertices.
        /// </summary>
        public readonly bool RecalculateBounds;

        /// <summary>
        /// Allow capturing a renderer whose component is disabled (its GameObject must still be active).
        /// </summary>
        public readonly bool AllowDisabledRenderer;

        public CaptureOptions(bool bakeScaleIntoVertices, bool recalculateBounds, bool allowDisabledRenderer)
        {
            BakeScaleIntoVertices = bakeScaleIntoVertices;
            RecalculateBounds = recalculateBounds;
            AllowDisabledRenderer = allowDisabledRenderer;
        }

        /// <summary>Local-space vertices drawn with the lossy scale, BakeMesh bounds, skip disabled renderers.</summary>
        public static CaptureOptions Default => new CaptureOptions(
            bakeScaleIntoVertices: false,
            recalculateBounds: false,
            allowDisabledRenderer: false);
    }
}
