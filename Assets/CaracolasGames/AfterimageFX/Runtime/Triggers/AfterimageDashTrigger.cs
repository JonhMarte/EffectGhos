using System;
using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Spawns ghosts on an <see cref="AfterimageController"/> during a dash. Start it with
    /// <see cref="BeginDash"/> and end it with <see cref="EndDash"/>, or use <see cref="Dash(float)"/>
    /// for a timed dash. Your movement code, an animation event or any script can call these.
    /// </summary>
    /// <remarks>
    /// <para><b>Composable:</b> like <see cref="SpeedAfterimageTrigger"/>, it calls
    /// <see cref="AfterimageController.Spawn"/> at its own interval instead of Play/Stop, so it can run
    /// together with the speed trigger and manual Play. The controller spawns at most one ghost per frame.</para>
    /// <para><b>Safety:</b> an End call can be missed (for example an animation transition skips the
    /// event that ends the dash). <see cref="MaxDashDuration"/> ends any dash that lasts too long.
    /// Calling BeginDash while dashing restarts the safety timer; dashes do not nest.</para>
    /// <para><b>Dash profile:</b> optionally the controller switches to another profile during the dash.
    /// At the end the previous profile is restored, unless something else changed the controller's
    /// profile meanwhile (then it is left alone).</para>
    /// <para>Spawns happen in LateUpdate, so the first ghost of a dash started from Update or from an
    /// animation event captures the pose of that same frame.</para>
    /// </remarks>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Afterimage Dash Trigger")]
    public sealed class AfterimageDashTrigger : MonoBehaviour
    {
        [SerializeField, Tooltip("Controller that spawns the ghosts. Empty = the one on this GameObject.")]
        private AfterimageController controller;

        [SerializeField, Tooltip("Optional profile used only during the dash (e.g. Speed Dash). Empty = keep the controller's profile.")]
        private AfterimageProfile dashProfile;

        [SerializeField, Tooltip("Use the active profile's Spawn Interval. Off = use Custom Interval.")]
        private bool useProfileInterval = true;

        [SerializeField, Min(AfterimageProfile.MinSpawnInterval), Tooltip("Seconds between ghosts when Use Profile Interval is off.")]
        private float customInterval = 0.03f;

        [SerializeField, Min(0f), Tooltip("Any dash ends automatically after this many seconds, in case EndDash is never called. 0 = no limit (not recommended with animation events).")]
        private float maxDashDuration = 1f;

        private float _dashStart;
        private float _dashEnd = float.PositiveInfinity;
        private float _nextSpawnTime;
        private bool _profileSwapped;
        private AfterimageProfile _profileBeforeDash;

        /// <summary>Raised when a dash starts (true) or ends (false).</summary>
        public event Action<bool> DashChanged;

        /// <summary>True between BeginDash/Dash and the end of the dash.</summary>
        public bool IsDashing { get; private set; }

        /// <summary>Controller driven by this trigger.</summary>
        public AfterimageController Controller
        {
            get => controller;
            set => controller = value;
        }

        /// <summary>Profile used during dashes, or null to keep the controller's profile.</summary>
        public AfterimageProfile DashProfile
        {
            get => dashProfile;
            set => dashProfile = value;
        }

        /// <summary>Safety limit in seconds for any dash (0 = none).</summary>
        public float MaxDashDuration
        {
            get => maxDashDuration;
            set => maxDashDuration = float.IsNaN(value) ? 0f : Mathf.Max(0f, value);
        }

        /// <summary>
        /// Start a dash that lasts until <see cref="EndDash"/> (or <see cref="MaxDashDuration"/>).
        /// While already dashing it only extends the dash.
        /// </summary>
        public void BeginDash()
        {
            StartDash(float.PositiveInfinity);
        }

        /// <summary>Start a dash that ends by itself after <paramref name="duration"/> seconds.</summary>
        public void Dash(float duration)
        {
            if (float.IsNaN(duration) || duration <= 0f)
            {
                return;
            }

            StartDash(duration);
        }

        /// <summary>End the current dash. Does nothing when not dashing.</summary>
        public void EndDash()
        {
            if (!IsDashing)
            {
                return;
            }

            IsDashing = false;
            RestoreProfile();
            DashChanged?.Invoke(false);
        }

        private void StartDash(float duration)
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            float now = Time.time;
            _dashStart = now;
            _dashEnd = now + duration;

            if (IsDashing)
            {
                return; // extend / restart timers only
            }

            IsDashing = true;
            _nextSpawnTime = now; // first ghost in this frame's LateUpdate
            SwapProfile();
            DashChanged?.Invoke(true);
        }

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponent<AfterimageController>();
            }
        }

        private void OnDisable()
        {
            EndDash();
        }

        private void LateUpdate()
        {
            if (!IsDashing)
            {
                return;
            }

            float now = Time.time;
            bool timedOut = now >= _dashEnd || (maxDashDuration > 0f && now - _dashStart >= maxDashDuration);

            if (controller != null && now >= _nextSpawnTime)
            {
                _nextSpawnTime = now + Interval();
                controller.Spawn();
            }

            if (timedOut)
            {
                EndDash();
            }
        }

        private float Interval()
        {
            float interval = useProfileInterval && controller != null
                ? controller.Profile.SpawnInterval
                : Mathf.Max(AfterimageProfile.MinSpawnInterval, customInterval);
            return AfterimageQuality.ScaleInterval(interval);
        }

        private void SwapProfile()
        {
            _profileSwapped = false;
            if (dashProfile == null || controller == null)
            {
                return;
            }

            _profileBeforeDash = controller.UsesDefaultProfile ? null : controller.Profile;
            controller.SetProfile(dashProfile);
            _profileSwapped = true;
        }

        private void RestoreProfile()
        {
            if (!_profileSwapped)
            {
                return;
            }

            _profileSwapped = false;
            if (controller != null && !controller.UsesDefaultProfile && controller.Profile == dashProfile)
            {
                controller.SetProfile(_profileBeforeDash);
            }

            _profileBeforeDash = null;
        }
    }
}
