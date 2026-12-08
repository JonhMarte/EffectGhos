using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// On/off decision from a speed with hysteresis and a minimum active time, so a speed that
    /// hovers around the threshold does not make the effect flicker. Plain C#.
    /// </summary>
    /// <remarks>
    /// Turns on when speed ≥ <see cref="StartSpeed"/>. Turns off when speed &lt; <see cref="StopSpeed"/>
    /// and it has been on for at least <see cref="MinActiveTime"/> seconds.
    /// </remarks>
    public sealed class AfterimageSpeedGate
    {
        private float _startSpeed = 6f;
        private float _stopSpeed = 4f;
        private float _activeSince;

        /// <summary>Speed (m/s) that turns the gate on (≥ 0).</summary>
        public float StartSpeed
        {
            get => _startSpeed;
            set => _startSpeed = float.IsNaN(value) ? 0f : Mathf.Max(0f, value);
        }

        /// <summary>Speed (m/s) below which the gate turns off. Clamped to at most <see cref="StartSpeed"/>.</summary>
        public float StopSpeed
        {
            get => Mathf.Min(_stopSpeed, _startSpeed);
            set => _stopSpeed = float.IsNaN(value) ? 0f : Mathf.Max(0f, value);
        }

        /// <summary>Seconds the gate stays on at least, once turned on.</summary>
        public float MinActiveTime { get; set; } = 0.15f;

        /// <summary>Current state.</summary>
        public bool IsActive { get; private set; }

        /// <summary>Turn off immediately.</summary>
        public void Reset()
        {
            IsActive = false;
        }

        /// <summary>Feed the current speed.</summary>
        /// <returns>True when the state changed.</returns>
        public bool Update(float speed, float now)
        {
            if (float.IsNaN(speed))
            {
                return false;
            }

            if (!IsActive)
            {
                if (speed >= StartSpeed)
                {
                    IsActive = true;
                    _activeSince = now;
                    return true;
                }

                return false;
            }

            if (speed < StopSpeed && now - _activeSince >= MinActiveTime)
            {
                IsActive = false;
                return true;
            }

            return false;
        }
    }
}
