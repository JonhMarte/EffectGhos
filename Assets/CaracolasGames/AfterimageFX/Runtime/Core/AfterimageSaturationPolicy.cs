namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// What happens when a new ghost is requested while <c>MaxActiveGhosts</c> ghosts are alive.
    /// </summary>
    /// <remarks>
    /// The brief listed "discard new" and "do not generate" separately; both mean the request is
    /// dropped without creating anything, so they are one option here. Dropped requests are counted
    /// in <see cref="AfterimagePoolStats.Discarded"/>.
    /// </remarks>
    public enum AfterimageSaturationPolicy
    {
        /// <summary>The oldest ghost is cut short and reused for the new one. The trail stays continuous.</summary>
        RecycleOldest = 0,

        /// <summary>The new ghost is not created until an older one finishes. Older ghosts live their full life.</summary>
        DiscardNew = 1,
    }
}
