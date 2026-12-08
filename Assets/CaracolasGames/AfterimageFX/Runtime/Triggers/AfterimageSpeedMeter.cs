using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Turns position samples or external speed values into a smoothed speed, robust against
    /// zero/invalid delta time and teleports. Plain C#: no Unity callbacks, easy to test.
    /// </summary>
    public sealed class AfterimageSpeedMeter
    {
        /// <summary>Delta times at or below this are ignored (paused game, duplicate frames).</summary>
        public const float MinDeltaTime = 1e-5f;

        private Vector3 _reference;
        private bool _hasReference;

        /// <summary>
        /// Raw speeds above this (m/s) are treated as teleports: the sample is discarded and the
        /// position becomes the new reference. Values ≤ 0 disable the check.
        /// </summary>
        public float MaxPlausibleSpeed { get; set; } = 100f;

        /// <summary>Ignore vertical movement (jumps, falls) when measuring positions.</summary>
        public bool IgnoreVertical { get; set; }

        /// <summary>
        /// Smoothing time constant in seconds (exponential). 0 = no smoothing (raw speed).
        /// About 63 % of a speed change is reached after this time.
        /// </summary>
        public float SmoothingTime { get; set; } = 0.08f;

        /// <summary>Smoothed speed in m/s (never negative).</summary>
        public float Speed { get; private set; }

        /// <summary>Last accepted raw speed in m/s.</summary>
        public float RawSpeed { get; private set; }

        /// <summary>Samples discarded as teleports since the last <see cref="Reset"/>.</summary>
        public int RejectedSamples { get; private set; }

        /// <summary>Forget the reference position and set the speed to 0.</summary>
        public void Reset()
        {
            _hasReference = false;
            Speed = 0f;
            RawSpeed = 0f;
            RejectedSamples = 0;
        }

        /// <summary>
        /// Use <paramref name="position"/> as the new reference without producing a speed sample.
        /// Call it after a deliberate teleport (respawn, cutscene cut) so it is not seen as motion.
        /// </summary>
        public void SetReference(Vector3 position)
        {
            _reference = position;
            _hasReference = IsFinite(position);
        }

        /// <summary>
        /// Add a position sample taken <paramref name="deltaTime"/> seconds after the previous one.
        /// </summary>
        /// <returns>True if the sample updated the speed.</returns>
        public bool AddPosition(Vector3 position, float deltaTime)
        {
            if (!IsFinite(position))
            {
                return false;
            }

            if (!_hasReference)
            {
                SetReference(position);
                return false;
            }

            if (!(deltaTime > MinDeltaTime) || float.IsInfinity(deltaTime))
            {
                // Paused or broken frame: keep the old reference so the motion is measured later.
                return false;
            }

            Vector3 delta = position - _reference;
            if (IgnoreVertical)
            {
                delta.y = 0f;
            }

            float raw = delta.magnitude / deltaTime;
            _reference = position;

            if (MaxPlausibleSpeed > 0f && raw > MaxPlausibleSpeed)
            {
                RejectedSamples++;
                return false; // teleport: new reference, speed unchanged
            }

            return AddSpeed(raw, deltaTime);
        }

        /// <summary>
        /// Add an externally measured speed (any sign; its absolute value is used).
        /// </summary>
        /// <returns>True if the sample updated the speed.</returns>
        public bool AddSpeed(float rawSpeed, float deltaTime)
        {
            if (float.IsNaN(rawSpeed) || float.IsInfinity(rawSpeed))
            {
                return false;
            }

            rawSpeed = Mathf.Abs(rawSpeed);
            RawSpeed = rawSpeed;

            if (SmoothingTime <= 0f)
            {
                Speed = rawSpeed;
                return true;
            }

            if (!(deltaTime > MinDeltaTime) || float.IsInfinity(deltaTime))
            {
                return false;
            }

            float k = 1f - Mathf.Exp(-deltaTime / SmoothingTime);
            Speed += (rawSpeed - Speed) * k;
            if (Speed < 1e-4f)
            {
                Speed = 0f;
            }

            return true;
        }

        private static bool IsFinite(Vector3 v)
        {
            return !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
                     float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
        }
    }
}
