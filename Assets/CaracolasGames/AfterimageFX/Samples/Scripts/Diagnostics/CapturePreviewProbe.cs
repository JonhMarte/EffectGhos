using UnityEngine;

namespace CaracolasGames.AfterimageFX.Samples
{
    /// <summary>
    /// Development probe: periodically captures a SkinnedMeshRenderer into pooled, fading ghosts
    /// using an <see cref="AfterimageProfile"/>. It stands in for the real controller (Phase 7).
    /// </summary>
    /// <remarks>
    /// Ownership: ghosts belong to an <see cref="AfterimagePool"/>. Disabling the probe hides all
    /// ghosts (they stay pooled); destroying it destroys every ghost, mesh and the container.
    /// When no profile is assigned the probe creates a default one at runtime and destroys it later.
    /// </remarks>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Diagnostics/Capture Preview Probe")]
    public sealed class CapturePreviewProbe : MonoBehaviour
    {
        [SerializeField, Tooltip("Renderer whose pose is captured.")]
        private SkinnedMeshRenderer target;

        [SerializeField, Tooltip("Look, timing and limits. Can be swapped during Play Mode.")]
        private AfterimageProfile profile;

        [SerializeField, Tooltip("Spawn ghosts continuously in Play Mode. Off = only the 'Capture Now' context menu.")]
        private bool autoCapture = true;

        [SerializeField, Tooltip("Bake the Transform scale into the vertices instead of applying it to the ghost Transform.")]
        private bool bakeScaleIntoVertices = false;

        [SerializeField, Tooltip("Create the maximum number of ghosts up front, so none is created during play.")]
        private bool prewarm = true;

        [SerializeField, Tooltip("Show the pool counters above the target in the Game view.")]
        private bool showDebugCounters = true;

        [SerializeField, Tooltip("Log failed captures to the Console.")]
        private bool logFailures = true;

        private AfterimagePool _pool;
        private AfterimageProfile _fallbackProfile;
        private float _nextCaptureTime;

        /// <summary>The pool (for debugging and tests).</summary>
        public AfterimagePool Pool => _pool;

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
            AfterimageProfile p = Profile;
            _pool = new AfterimagePool(p.MaxActiveGhosts, p.SaturationPolicy, $"Afterimages ({name})");
            if (prewarm)
            {
                _pool.Prewarm(p.MaxActiveGhosts);
            }
        }

        private void Update()
        {
            AfterimageProfile p = Profile;
            _pool.MaxActive = p.MaxActiveGhosts; // follows live profile edits and swaps
            _pool.Policy = p.SaturationPolicy;
            _pool.Tick();

            float now = p.UseUnscaledTime ? Time.unscaledTime : Time.time;
            if (autoCapture && now >= _nextCaptureTime)
            {
                _nextCaptureTime = now + p.SpawnInterval;
                CaptureNow();
            }
        }

        private void OnDisable()
        {
            _pool?.ReleaseAll();
        }

        private void OnDestroy()
        {
            _pool?.Dispose();
            AfterimageObjectUtility.SafeDestroy(_fallbackProfile);
        }

        /// <summary>Capture the target's current pose and start its fade.</summary>
        [ContextMenu("Capture Now")]
        public void CaptureNow()
        {
            if (_pool == null || !_pool.TryAcquire(out AfterimageInstance ghost))
            {
                return; // pool full with DiscardNew
            }

            AfterimageProfile p = Profile;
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

            _pool.Activate(ghost); // not playing (failed / zero duration) → back to the pool
        }

        /// <summary>Hide every ghost (kept in the pool).</summary>
        [ContextMenu("Release All")]
        public void ReleaseAll()
        {
            _pool?.ReleaseAll();
        }

        private void OnGUI()
        {
            if (!showDebugCounters || _pool == null || target == null)
            {
                return;
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            Vector3 screen = cam.WorldToScreenPoint(target.transform.position + Vector3.up * 2.6f);
            if (screen.z <= 0f)
            {
                return;
            }

            AfterimagePoolStats s = _pool.Stats;
            string text = $"{Profile.name}\nactive {s.Active}/{_pool.MaxActive}  pooled {s.Inactive}\n" +
                          $"created {s.Created}  recycled {s.Recycled}  discarded {s.Discarded}";
            var rect = new Rect(screen.x - 110f, Screen.height - screen.y - 50f, 220f, 50f);
            GUI.Label(rect, text);
        }
    }
}
