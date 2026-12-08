namespace CaracolasGames.AfterimageFX
{
    /// <summary>Outcome of <see cref="AfterimageController.Spawn"/>.</summary>
    public enum AfterimageSpawnResult
    {
        /// <summary>A ghost was created and started fading.</summary>
        Spawned = 0,

        /// <summary>No target renderer is assigned (or it was destroyed).</summary>
        NotConfigured,

        /// <summary>Called outside Play Mode; ghosts are only spawned while playing.</summary>
        NotInPlayMode,

        /// <summary>The controller component is disabled or its GameObject is inactive.</summary>
        ControllerDisabled,

        /// <summary>Intensity is 0, so the ghost would be invisible; nothing was captured.</summary>
        ZeroIntensity,

        /// <summary>The profile's duration is 0, so the ghost would never be shown.</summary>
        ZeroDuration,

        /// <summary>The pool is full and the saturation policy is DiscardNew.</summary>
        PoolFull,

        /// <summary>The pose capture failed; see <see cref="AfterimageController.LastCaptureStatus"/>.</summary>
        CaptureFailed,

        /// <summary>
        /// A ghost was already spawned this frame (by another trigger or call). A second one would copy
        /// the same pose, so it is skipped.
        /// </summary>
        AlreadySpawnedThisFrame,

        /// <summary>
        /// The project-wide <see cref="AfterimageQuality.MaxCapturesPerFrame"/> budget was already used this
        /// frame. A playing controller retries on the next frame.
        /// </summary>
        FrameBudgetExceeded,
    }

    /// <summary>What <see cref="AfterimageController.Stop()"/> does with ghosts already on screen.</summary>
    public enum AfterimageStopMode
    {
        /// <summary>Stop spawning; existing ghosts finish their fade.</summary>
        LetGhostsFade = 0,

        /// <summary>Stop spawning and hide every ghost immediately.</summary>
        ClearImmediately = 1,
    }
}
