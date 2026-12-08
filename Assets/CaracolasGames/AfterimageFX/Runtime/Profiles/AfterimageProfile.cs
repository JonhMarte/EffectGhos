using System.Collections.Generic;
using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Reusable look and timing of an afterimage effect. Several characters can share one profile;
    /// swapping profiles needs no code changes.
    /// </summary>
    /// <remarks>
    /// <para>Validation is non-destructive: serialized values are never rewritten. Public getters
    /// return sanitized values (clamped ranges, linear curve when the curve is missing), and
    /// <see cref="GetValidationIssues"/> reports what looks wrong so the inspector can show it.</para>
    /// <para>Performance-relevant settings: <see cref="SpawnInterval"/> (one BakeMesh per spawn),
    /// <see cref="MaxActiveGhosts"/> (one mesh copy and one draw call per submesh per ghost) and
    /// <see cref="Duration"/> (how many ghosts are alive at once ≈ Duration / SpawnInterval).
    /// Opacity, color, curve, offset and scale have no measurable CPU cost.</para>
    /// </remarks>
    [CreateAssetMenu(fileName = "AfterimageProfile", menuName = "Caracolas Games/Afterimage FX/Profile", order = 0)]
    public sealed class AfterimageProfile : ScriptableObject
    {
        // Limits shared by the inspector attributes and the getters.
        public const float MinSpawnInterval = 0.01f;
        public const int MaxGhostsLimit = 128;

        [Header("Timing")]
        [SerializeField, Min(MinSpawnInterval), Tooltip("Seconds between ghosts while the effect is playing. PERFORMANCE: each ghost costs one BakeMesh.")]
        private float spawnInterval = 0.08f;

        [SerializeField, Min(0f), Tooltip("Lifetime of each ghost in seconds. 0 = ghosts are never shown.")]
        private float duration = 0.4f;

        [SerializeField, Tooltip("Keep fading while Time.timeScale is 0 (pause menus, hit-stop).")]
        private bool useUnscaledTime = false;

        [Header("Look")]
        [SerializeField, Tooltip("Material for every submesh. Must expose _GhostColor to fade (the included Ghost Unlit shader does). Empty = keep the character's own materials (no fade unless their shader exposes _GhostColor).")]
        private Material material;

        [SerializeField, Tooltip("Tint. Its alpha scales the opacity.")]
        private Color color = new Color(0.35f, 0.85f, 1f, 1f);

        [SerializeField, Range(0f, 1f), Tooltip("Opacity when the ghost appears.")]
        private float startOpacity = 0.6f;

        [SerializeField, Range(0f, 1f), Tooltip("Opacity when the ghost disappears.")]
        private float endOpacity = 0f;

        [SerializeField, Tooltip("Blend from start (0) to end (1) opacity over the ghost's normalized age. Empty = linear.")]
        private AnimationCurve fadeCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [Header("Placement")]
        [SerializeField, Tooltip("Displacement from the captured pose, in metres.")]
        private Vector3 offset = Vector3.zero;

        [SerializeField, Tooltip("World: fixed axes. Local: relative to the character's rotation.")]
        private AfterimageOffsetSpace offsetSpace = AfterimageOffsetSpace.Local;

        [SerializeField, Min(0.01f), Tooltip("Uniform scale multiplier around the renderer's pivot.")]
        private float scale = 1f;

        [Header("Limits")]
        [SerializeField, Range(1, MaxGhostsLimit), Tooltip("Maximum ghosts alive at once for one character. PERFORMANCE: memory and draw calls grow with this value.")]
        private int maxActiveGhosts = 10;

        [SerializeField, Tooltip("When Max Active Ghosts are alive: Recycle Oldest cuts the oldest ghost short and reuses it (continuous trail); Discard New skips new ghosts until one finishes.")]
        private AfterimageSaturationPolicy saturationPolicy = AfterimageSaturationPolicy.RecycleOldest;

        // ---- sanitized accessors ---------------------------------------------------

        /// <summary>Seconds between ghosts (≥ <see cref="MinSpawnInterval"/>).</summary>
        public float SpawnInterval => Sanitize(spawnInterval, MinSpawnInterval, float.MaxValue, 0.08f);

        /// <summary>Ghost lifetime in seconds (≥ 0).</summary>
        public float Duration => Sanitize(duration, 0f, float.MaxValue, 0.4f);

        /// <summary>Whether ghosts fade with unscaled time.</summary>
        public bool UseUnscaledTime => useUnscaledTime;

        /// <summary>Override material, or null to keep the character's materials.</summary>
        public Material Material => material;

        /// <summary>Tint (alpha scales opacity).</summary>
        public Color Color => color;

        /// <summary>Opacity at spawn (0..1).</summary>
        public float StartOpacity => Sanitize(startOpacity, 0f, 1f, 0.6f);

        /// <summary>Opacity at the end of life (0..1).</summary>
        public float EndOpacity => Sanitize(endOpacity, 0f, 1f, 0f);

        /// <summary>Fade curve, or null when missing/empty (treated as linear).</summary>
        public AnimationCurve FadeCurve => fadeCurve != null && fadeCurve.length > 0 ? fadeCurve : null;

        /// <summary>Offset from the captured pose.</summary>
        public Vector3 Offset => IsFinite(offset) ? offset : Vector3.zero;

        /// <summary>Space of <see cref="Offset"/>.</summary>
        public AfterimageOffsetSpace OffsetSpace => offsetSpace;

        /// <summary>Uniform scale multiplier (&gt; 0).</summary>
        public float Scale => Sanitize(scale, 0.01f, float.MaxValue, 1f);

        /// <summary>Maximum ghosts alive at once (1..<see cref="MaxGhostsLimit"/>).</summary>
        public int MaxActiveGhosts => Mathf.Clamp(maxActiveGhosts, 1, MaxGhostsLimit);

        /// <summary>Behaviour when <see cref="MaxActiveGhosts"/> ghosts are alive.</summary>
        public AfterimageSaturationPolicy SaturationPolicy => saturationPolicy;

        /// <summary>
        /// Ghosts expected alive at once at continuous spawning: ceil(Duration / SpawnInterval).
        /// </summary>
        public int EstimatedConcurrentGhosts => Duration <= 0f ? 0 : Mathf.CeilToInt(Duration / SpawnInterval);

        // ---- conversions -----------------------------------------------------------

        /// <summary>Fade settings for one ghost. Allocation-free (the curve is shared, not copied).</summary>
        public AfterimageFadeSettings ToFadeSettings()
        {
            return new AfterimageFadeSettings(Duration, StartOpacity, EndOpacity, Color, FadeCurve, UseUnscaledTime);
        }

        /// <summary>Placement for one ghost.</summary>
        public AfterimagePlacement ToPlacement()
        {
            return new AfterimagePlacement(Offset, OffsetSpace, Scale);
        }

        // ---- validation ------------------------------------------------------------

        /// <summary>
        /// Append human-readable problems to <paramref name="issues"/> without changing anything.
        /// </summary>
        /// <returns>True when no issue was found.</returns>
        public bool GetValidationIssues(List<string> issues)
        {
            int before = issues.Count;

            if (!IsValid(spawnInterval) || spawnInterval < MinSpawnInterval)
            {
                issues.Add($"Spawn Interval must be at least {MinSpawnInterval} s; {SpawnInterval} s is used.");
            }

            if (!IsValid(duration) || duration < 0f)
            {
                issues.Add($"Duration must be 0 or more; {Duration} s is used.");
            }
            else if (duration == 0f)
            {
                issues.Add("Duration is 0: ghosts will never be shown.");
            }

            if (material != null && !AfterimageShaderProperties.SupportsFade(material))
            {
                issues.Add($"Material '{material.name}' has no {AfterimageShaderProperties.GhostColorName} property: ghosts will not fade.");
            }

            if ((startOpacity <= 0f && endOpacity <= 0f) || color.a <= 0f)
            {
                issues.Add("Opacity is always 0: ghosts will be invisible.");
            }

            if (fadeCurve == null || fadeCurve.length == 0)
            {
                issues.Add("Fade Curve is empty: a linear fade is used.");
            }

            if (!IsValid(scale) || scale < 0.01f)
            {
                issues.Add($"Scale must be greater than 0; {Scale} is used.");
            }

            if (EstimatedConcurrentGhosts > MaxActiveGhosts)
            {
                issues.Add($"About {EstimatedConcurrentGhosts} ghosts would be alive at once (Duration / Spawn Interval) but Max Active Ghosts is {MaxActiveGhosts}: the limit will be reached. ({(saturationPolicy == AfterimageSaturationPolicy.RecycleOldest ? "oldest ghosts will be cut short" : "some ghosts will be skipped")}).");
            }

            return issues.Count == before;
        }

        private readonly List<string> _issues = new List<string>();

        /// <summary>Issues found by the last <c>OnValidate</c> (editor only; empty at runtime).</summary>
        public IReadOnlyList<string> LastValidationIssues => _issues;

        private void OnValidate()
        {
            // Report only: never rewrite serialized data here.
            _issues.Clear();
            GetValidationIssues(_issues);
        }

        private void Reset()
        {
            spawnInterval = 0.08f;
            duration = 0.4f;
            useUnscaledTime = false;
            material = null;
            color = new Color(0.35f, 0.85f, 1f, 1f);
            startOpacity = 0.6f;
            endOpacity = 0f;
            fadeCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            offset = Vector3.zero;
            offsetSpace = AfterimageOffsetSpace.Local;
            scale = 1f;
            maxActiveGhosts = 10;
            saturationPolicy = AfterimageSaturationPolicy.RecycleOldest;
        }

        private static float Sanitize(float value, float min, float max, float fallback)
        {
            return IsValid(value) ? Mathf.Clamp(value, min, max) : fallback;
        }

        private static bool IsValid(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector3 v)
        {
            return IsValid(v.x) && IsValid(v.y) && IsValid(v.z);
        }
    }
}
