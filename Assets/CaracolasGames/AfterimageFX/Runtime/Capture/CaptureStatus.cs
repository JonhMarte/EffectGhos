namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Result of a pose capture attempt. Anything other than <see cref="Success"/>
    /// means the target mesh was left untouched.
    /// </summary>
    public enum CaptureStatus
    {
        /// <summary>The pose was baked into the target mesh.</summary>
        Success = 0,

        /// <summary>The renderer reference is null or was destroyed.</summary>
        NullRenderer,

        /// <summary>No target mesh was supplied to bake into.</summary>
        NullTargetMesh,

        /// <summary>The renderer component is disabled and disabled renderers are not allowed.</summary>
        RendererDisabled,

        /// <summary>The renderer's GameObject is not active in the hierarchy.</summary>
        GameObjectInactive,

        /// <summary>The renderer has no shared mesh assigned (static renderers: no MeshFilter, or the MeshFilter has no mesh).</summary>
        MissingSourceMesh,

        /// <summary>The renderer's shared mesh has no vertices.</summary>
        EmptySourceMesh,

        /// <summary>
        /// The target mesh is the renderer's own shared mesh. Baking into it would
        /// overwrite the character's mesh (possibly an asset), so it is refused.
        /// </summary>
        TargetIsSourceMesh,

        /// <summary>
        /// Multi-renderer capture: no source could be captured (the list is empty, or every renderer
        /// is null, disabled, inactive or invalid).
        /// </summary>
        NoSources,
    }
}
