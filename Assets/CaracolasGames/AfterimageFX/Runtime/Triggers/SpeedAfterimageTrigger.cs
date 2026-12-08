using System;
using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Spawns ghosts on an <see cref="AfterimageController"/> while the character moves faster than a
    /// threshold. Speed comes from your own code (<see cref="SetSpeed"/>/<see cref="SetVelocity"/>) or
    /// from measuring a Transform's displacement; it never reads Rigidbody or CharacterController.
    /// </summary>
    /// <remarks>
    /// <para><b>Composable:</b> the trigger calls <see cref="AfterimageController.Spawn"/> at its own
    /// interval instead of Play/Stop, so it can be combined with other triggers (dash, animation
    /// events) and with manual Play without them switching each other off. The controller spawns at
    /// most one ghost per frame however many sources ask.</para>
    /// <para><b>Robustness:</b> zero/invalid delta time is ignored; position jumps faster than
    /// Max Plausible Speed are treated as teleports; hysteresis (Start/Stop Speed) and a minimum
    /// active time stop flicker near the threshold; external speed that stops arriving decays to 0
    /// after External Timeout.</para>
    /// <para><b>Independent:</b> disabling this component stops its ghosts without touching the
    /// controller; disabling the controller makes this trigger's spawns fail harmlessly.</para>
    /// <para>Runs in LateUpdate, after animation and most movement code, so ghosts capture the pose
    /// of the current frame.</para>
    /// </remarks>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Speed Afterimage Trigger")]
    public sealed class SpeedAfterimageTrigger : MonoBehaviour
    {
        /// <summary>Where the speed comes from.</summary>
        public enum SpeedSource
        {
            /// <summary>Measure the displacement of <see cref="MeasuredTransform"/> every frame.</summary>
            MeasureTransform = 0,

            /// <summary>Use the values passed to <see cref="SetSpeed"/>/<see cref="SetVelocity"/>.</summary>
            External = 1,
        }

        [SerializeField, Tooltip("Controller that spawns the ghosts. Empty = the one on this GameObject.")]
        private AfterimageController controller;

        [Header("Speed source")]
        [SerializeField, Tooltip("Measure Transform: displacement of the measured Transform. External: values from SetSpeed()/SetVelocity() in your movement script.")]
        private SpeedSource source = SpeedSource.MeasureTransform;

        [SerializeField, Tooltip("Transform whose displacement is measured. Empty = this Transform.")]
        private Transform measuredTransform;

        [SerializeField, Tooltip("Ignore vertical movement (jumps and falls do not count as speed).")]
        private bool ignoreVertical = true;

        [SerializeField, Min(0f), Tooltip("External source only: seconds without SetSpeed() after which the speed is considered 0. 0 = keep the last value forever.")]
        private float externalTimeout = 0.25f;

        [Header("Threshold")]
        [SerializeField, Min(0f), Tooltip("Speed (m/s) at which ghosts start.")]
        private float startSpeed = 6f;

        [SerializeField, Min(0f), Tooltip("Speed (m/s) below which ghosts stop. Lower than Start Speed to avoid flicker (hysteresis).")]
        private float stopSpeed = 4.5f;

        [SerializeField, Min(0f), Tooltip("Once started, ghosts keep spawning for at least this many seconds.")]
        private float minActiveTime = 0.15f;

        [Header("Filtering")]
        [SerializeField, Min(0f), Tooltip("Smoothing time constant in seconds. 0 = raw speed.")]
        private float smoothingTime = 0.08f;

        [SerializeField, Min(0f), Tooltip("Faster jumps (m/s) are treated as teleports and ignored. 0 = no check.")]
        private float maxPlausibleSpeed = 100f;

        [Header("Spawning")]
        [SerializeField, Tooltip("Use the profile's Spawn Interval. Off = use Custom Interval.")]
        private bool useProfileInterval = true;

        [SerializeField, Min(AfterimageProfile.MinSpawnInterval), Tooltip("Seconds between ghosts when Use Profile Interval is off.")]
        private float customInterval = 0.08f;

        private readonly AfterimageSpeedMeter _meter = new AfterimageSpeedMeter();
        private readonly AfterimageSpeedGate _gate = new AfterimageSpeedGate();
        private float _externalSpeed;
        private float _externalTime = float.NegativeInfinity;
        private float _nextSpawnTime;

        /// <summary>Raised when the trigger turns on (true) or off (false).</summary>
        public event Action<bool> ActiveChanged;

        /// <summary>True while the speed is above the threshold and ghosts are being spawned.</summary>
        public bool IsActive => _gate.IsActive;

        /// <summary>Smoothed speed in m/s used for the decision.</summary>
        public float CurrentSpeed => _meter.Speed;

        /// <summary>Position samples discarded as teleports.</summary>
        public int RejectedTeleports => _meter.RejectedSamples;

        /// <summary>Controller driven by this trigger.</summary>
        public AfterimageController Controller
        {
            get => controller;
            set => controller = value;
        }

        /// <summary>Speed source in use.</summary>
        public SpeedSource Source
        {
            get => source;
            set
            {
                if (source != value)
                {
                    source = value;
                    ResetMeasurement();
                }
            }
        }

        /// <summary>Transform measured in <see cref="SpeedSource.MeasureTransform"/> mode.</summary>
        public Transform MeasuredTransform
        {
            get => measuredTransform != null ? measuredTransform : transform;
            set
            {
                measuredTransform = value;
                ResetMeasurement();
            }
        }

        /// <summary>
        /// Report the character's speed in m/s from your own movement code. Switches nothing by itself:
        /// it is used when <see cref="Source"/> is <see cref="SpeedSource.External"/>.
        /// </summary>
        public void SetSpeed(float worldUnitsPerSecond)
        {
            if (float.IsNaN(worldUnitsPerSecond) || float.IsInfinity(worldUnitsPerSecond))
            {
                return;
            }

            _externalSpeed = Mathf.Abs(worldUnitsPerSecond);
            _externalTime = Time.time;
        }

        /// <summary>Report a velocity; its magnitude (horizontal only if Ignore Vertical) is used as speed.</summary>
        public void SetVelocity(Vector3 velocity)
        {
            if (ignoreVertical)
            {
                velocity.y = 0f;
            }

            SetSpeed(velocity.magnitude);
        }

        /// <summary>
        /// Forget the measured motion (speed 0, trigger off). Call after teleporting the character
        /// so the jump is not read as speed.
        /// </summary>
        public void ResetMeasurement()
        {
            _meter.Reset();
            bool wasActive = _gate.IsActive;
            _gate.Reset();
            _externalSpeed = 0f;
            _externalTime = float.NegativeInfinity;
            if (isActiveAndEnabled && source == SpeedSource.MeasureTransform)
            {
                _meter.SetReference(MeasuredTransform.position);
            }

            if (wasActive)
            {
                ActiveChanged?.Invoke(false);
            }
        }

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponent<AfterimageController>();
            }
        }

        private void OnEnable()
        {
            ResetMeasurement();
        }

        private void OnDisable()
        {
            ResetMeasurement();
        }

        private void LateUpdate()
        {
            ApplySettings();
            float dt = Time.deltaTime;
            float now = Time.time;

            if (source == SpeedSource.MeasureTransform)
            {
                _meter.AddPosition(MeasuredTransform.position, dt);
            }
            else
            {
                bool stale = externalTimeout > 0f && now - _externalTime > externalTimeout;
                _meter.AddSpeed(stale ? 0f : _externalSpeed, dt);
            }

            if (_gate.Update(_meter.Speed, now))
            {
                if (_gate.IsActive)
                {
                    _nextSpawnTime = now; // first ghost right away
                }

                ActiveChanged?.Invoke(_gate.IsActive);
            }

            if (_gate.IsActive && controller != null && now >= _nextSpawnTime)
            {
                _nextSpawnTime = now + Interval();
                controller.Spawn();
            }
        }

        private float Interval()
        {
            float interval = useProfileInterval && controller != null
                ? controller.Profile.SpawnInterval
                : Mathf.Max(AfterimageProfile.MinSpawnInterval, customInterval);
            return AfterimageQuality.ScaleInterval(interval);
        }

        private void ApplySettings()
        {
            _meter.IgnoreVertical = ignoreVertical;
            _meter.SmoothingTime = smoothingTime;
            _meter.MaxPlausibleSpeed = maxPlausibleSpeed;
            _gate.StartSpeed = startSpeed;
            _gate.StopSpeed = stopSpeed;
            _gate.MinActiveTime = minActiveTime;
        }
    }
}
