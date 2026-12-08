using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// How one ghost looks over its life. Values are clamped on construction.
    /// </summary>
    /// <remarks>
    /// Opacity at normalized age t (0..1) is
    /// <c>Color.a * Lerp(StartOpacity, EndOpacity, FadeCurve(t))</c>; RGB is <see cref="Color"/>.
    /// FadeCurve maps age to blend (0 = start opacity, 1 = end opacity); null means linear.
    /// </remarks>
    public readonly struct AfterimageFadeSettings
    {
        /// <summary>Lifetime in seconds. 0 means the ghost is never shown.</summary>
        public readonly float Duration;

        /// <summary>Opacity multiplier at the start of the life (0..1).</summary>
        public readonly float StartOpacity;

        /// <summary>Opacity multiplier at the end of the life (0..1).</summary>
        public readonly float EndOpacity;

        /// <summary>Tint; its alpha scales the opacity.</summary>
        public readonly Color Color;

        /// <summary>Optional blend curve over normalized age. Null = linear.</summary>
        public readonly AnimationCurve FadeCurve;

        /// <summary>Use unscaled time (ghosts keep fading while Time.timeScale is 0).</summary>
        public readonly bool UseUnscaledTime;

        public AfterimageFadeSettings(
            float duration,
            float startOpacity,
            float endOpacity,
            Color color,
            AnimationCurve fadeCurve = null,
            bool useUnscaledTime = false)
        {
            Duration = float.IsNaN(duration) ? 0f : Mathf.Max(0f, duration);
            StartOpacity = Mathf.Clamp01(startOpacity);
            EndOpacity = Mathf.Clamp01(endOpacity);
            Color = color;
            FadeCurve = fadeCurve;
            UseUnscaledTime = useUnscaledTime;
        }

        /// <summary>0.35 s, from 0.6 to 0 opacity, light cyan, linear.</summary>
        public static AfterimageFadeSettings Default =>
            new AfterimageFadeSettings(0.35f, 0.6f, 0f, new Color(0.35f, 0.85f, 1f, 1f));

        /// <summary>Current time in the clock these settings use.</summary>
        public float Now => UseUnscaledTime ? Time.unscaledTime : Time.time;

        /// <summary>Color with faded alpha at normalized age <paramref name="t"/> (clamped to 0..1).</summary>
        public Color Evaluate(float t)
        {
            t = Mathf.Clamp01(t);
            float blend = FadeCurve != null ? FadeCurve.Evaluate(t) : t;
            float opacity = Mathf.LerpUnclamped(StartOpacity, EndOpacity, blend);
            Color c = Color;
            c.a = Mathf.Clamp01(c.a * opacity);
            return c;
        }
    }
}
