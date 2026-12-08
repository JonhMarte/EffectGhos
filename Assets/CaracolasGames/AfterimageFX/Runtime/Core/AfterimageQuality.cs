using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Project-wide safety limits and quality scaling, shared by every <see cref="AfterimageController"/>.
    /// Set them from your own quality settings code (for example per platform or per graphics tier).
    /// </summary>
    /// <remarks>
    /// <para><b>Max Captures Per Frame</b> caps how many ghosts all characters together may capture in
    /// one frame. Capturing is the expensive part (one BakeMesh per skinned part), so this bounds the
    /// worst-case frame when many characters trigger at once. Spawns over the budget return
    /// <see cref="AfterimageSpawnResult.FrameBudgetExceeded"/>; a playing controller retries on the next
    /// frame instead of waiting a whole interval.</para>
    /// <para><b>Spawn Interval Multiplier</b> (1 or more) stretches every spawn interval (controller,
    /// speed trigger, dash trigger) without editing profiles: 2 = half as many ghosts.</para>
    /// <para>The values are static and reset when Play Mode starts, also with domain reload disabled.</para>
    /// </remarks>
    public static class AfterimageQuality
    {
        private static int s_MaxCapturesPerFrame;
        private static float s_SpawnIntervalMultiplier = 1f;
        private static int s_Frame = -1;
        private static int s_Captures;

        /// <summary>Maximum ghost captures per frame across all characters. 0 = unlimited (default).</summary>
        public static int MaxCapturesPerFrame
        {
            get => s_MaxCapturesPerFrame;
            set => s_MaxCapturesPerFrame = Mathf.Max(0, value);
        }

        /// <summary>Multiplier applied to every spawn interval. Clamped to 1..100; NaN is ignored. Default 1.</summary>
        public static float SpawnIntervalMultiplier
        {
            get => s_SpawnIntervalMultiplier;
            set
            {
                if (!float.IsNaN(value))
                {
                    s_SpawnIntervalMultiplier = Mathf.Clamp(value, 1f, 100f);
                }
            }
        }

        /// <summary>Captures done so far in the current frame (all characters).</summary>
        public static int CapturesThisFrame => s_Frame == Time.frameCount ? s_Captures : 0;

        /// <summary>True if another capture fits in this frame's budget.</summary>
        public static bool HasCaptureBudget => s_MaxCapturesPerFrame <= 0 || CapturesThisFrame < s_MaxCapturesPerFrame;

        /// <summary>Interval scaled by <see cref="SpawnIntervalMultiplier"/>.</summary>
        public static float ScaleInterval(float interval) => interval * s_SpawnIntervalMultiplier;

        /// <summary>Restore the defaults (unlimited captures, multiplier 1).</summary>
        public static void ResetToDefaults()
        {
            s_MaxCapturesPerFrame = 0;
            s_SpawnIntervalMultiplier = 1f;
            s_Frame = -1;
            s_Captures = 0;
        }

        internal static void RegisterCapture()
        {
            int frame = Time.frameCount;
            if (s_Frame != frame)
            {
                s_Frame = frame;
                s_Captures = 0;
            }

            s_Captures++;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => ResetToDefaults();
    }
}
