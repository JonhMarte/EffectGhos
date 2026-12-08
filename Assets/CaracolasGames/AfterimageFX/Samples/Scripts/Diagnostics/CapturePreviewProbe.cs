using UnityEngine;

namespace CaracolasGames.AfterimageFX.Samples
{
    /// <summary>
    /// Development probe: periodically captures a SkinnedMeshRenderer into fading ghosts using an
    /// <see cref="AfterimageProfile"/>. It stands in for the real controller (Phase 7): no pooling,
    /// and new ghosts are simply skipped when the profile's limit is reached.
    /// </summary>
    /// <remarks>
    /// Ownership: ghosts belong to an <see cref="AfterimageActiveSet"/> that destroys each one when
    /// its fade ends. Disabling the probe releases all ghosts; destroying it disposes the set.
    /// When no profile is assigned the probe creates a default one at runtime and destroys it later.
    /// </remarks>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Diagnostics/Capture Preview Probe")]
    public sealed class CapturePreviewProbe : MonoBehaviour
    {
        [SerializeField, Tooltip("Renderer whose pose is captured.")]
        private SkinnedMeshRenderer target;

        [SerializeField, Tooltip("Look and timing. Can be swapped during Play Mode.")]
        private AfterimageProfile profile;

        [SerializeField, Tooltip("Spawn ghosts continuously in Play Mode. Off = only the 'Capture Now' context menu.")]
        private bool autoCapture = true;

        [SerializeField, Tooltip("Bake the Transform scale into the vertices instead of applying it to the ghost Transform.")]
        private bool bakeScaleIntoVertices = false;

        [SerializeField, Tooltip("Log failed captures to the Console.")]
        private bool logFailures = true;

        private AfterimageActiveSet _ghosts;
        private AfterimageProfile _fallbackProfile;
        private float _nextCaptureTime;

        /// <summary>Ghosts currently alive (for debugging).</summary>
        public int ActiveCount => _ghosts?.Count ?? 0;

        /// <summary>The profile in use (the assigned one, or the runtime default).</summary>
        public AfterimageProfile Profile
        {
            get
            {
                if (profile != null)
                {
                    return profile;
                }

                if (_fallbackProfile == null)
                {
                    _fallbackProfile = ScriptableObject.CreateInstance<AfterimageProfile>();
                    _fallbackProfile.name = "Default Profile (runtime)";
                    _fallbackProfile.hideFlags = HideFlags.DontSave;
                }

                return _fallbackProfile;
            }
            set => profile = value;
        }

        private void Awake()
        {
            _ghosts = new AfterimageActiveSet();
        }

        private void Update()
        {
            _ghosts.Tick();

            AfterimageProfile p = Profile;
            float now = p.UseUnscaledTime ? Time.unscaledTime : Time.time;
            if (autoCapture && now >= _nextCaptureTime)
            {
                _nextCaptureTime = now + p.SpawnInterval;
                CaptureNow();
            }
        }

        private void OnDisable()
        {
            _ghosts?.ReleaseAll();
        }

        private void OnDestroy()
        {
            _ghosts?.Dispose();
            AfterimageObjectUtility.SafeDestroy(_fallbackProfile);
        }

        /// <summary>Capture the target's current pose and start its fade.</summary>
        [ContextMenu("Capture Now")]
        public void CaptureNow()
        {
            AfterimageProfile p = Profile;
            if (_ghosts == null || _ghosts.Count >= p.MaxActiveGhosts)
            {
                return;
            }

            AfterimageInstance ghost = AfterimageInstance.Create("Afterimage (probe)");
            var options = new CaptureOptions(bakeScaleIntoVertices, recalculateBounds: false, allowDisabledRenderer: false);
            CaptureStatus status = ghost.CaptureFrom(target, p.Material, options, p.ToPlacement());

            if (status == CaptureStatus.Success)
            {
                ghost.Begin(p.ToFadeSettings());
            }
            else if (logFailures)
            {
                Debug.LogWarning($"[Afterimage FX probe] Capture failed: {status}", this);
            }

            _ghosts.Add(ghost); // ghosts that did not start are released (destroyed) immediately
        }

        /// <summary>Destroy every ghost this probe owns.</summary>
        [ContextMenu("Release All")]
        public void ReleaseAll()
        {
            _ghosts?.ReleaseAll();
        }
    }
}
