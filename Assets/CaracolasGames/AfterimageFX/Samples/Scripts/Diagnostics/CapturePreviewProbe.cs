using UnityEngine;

namespace CaracolasGames.AfterimageFX.Samples
{
    /// <summary>
    /// Development probe: periodically captures a SkinnedMeshRenderer into fading
    /// <see cref="AfterimageInstance"/> ghosts. It stands in for the real controller (Phase 7):
    /// no profile asset, no pooling, a plain cap on active ghosts.
    /// </summary>
    /// <remarks>
    /// Ownership: ghosts belong to an <see cref="AfterimageActiveSet"/> that destroys each one when
    /// its fade ends. Disabling the probe releases all ghosts; destroying it disposes the set.
    /// </remarks>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Diagnostics/Capture Preview Probe")]
    public sealed class CapturePreviewProbe : MonoBehaviour
    {
        [Header("Capture")]
        [SerializeField, Tooltip("Renderer whose pose is captured.")]
        private SkinnedMeshRenderer target;

        [SerializeField, Tooltip("Material for every submesh. Must expose _GhostColor to fade. Empty = keep the character's materials (they will not fade unless their shader exposes _GhostColor).")]
        private Material overrideMaterial;

        [SerializeField, Tooltip("Bake the Transform scale into the vertices instead of applying it to the ghost Transform.")]
        private bool bakeScaleIntoVertices = false;

        [SerializeField, Tooltip("Seconds between automatic captures in Play Mode. 0 = only manual captures.")]
        [Min(0f)]
        private float autoCaptureInterval = 0.08f;

        [SerializeField, Tooltip("No new ghost is created while this many are alive.")]
        [Range(1, 64)]
        private int maxActive = 12;

        [Header("Fade")]
        [SerializeField, Min(0f), Tooltip("Lifetime in seconds. 0 = ghosts are never shown.")]
        private float duration = 0.5f;

        [SerializeField, Range(0f, 1f)] private float startOpacity = 0.7f;
        [SerializeField, Range(0f, 1f)] private float endOpacity = 0f;
        [SerializeField] private Color color = new Color(0.35f, 0.85f, 1f, 1f);

        [SerializeField, Tooltip("Blend from start (0) to end (1) opacity over normalized age.")]
        private AnimationCurve fadeCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [SerializeField] private bool useUnscaledTime = false;

        [SerializeField, Tooltip("Log failed captures to the Console.")]
        private bool logFailures = true;

        private AfterimageActiveSet _ghosts;
        private float _nextCaptureTime;

        /// <summary>Ghosts currently alive (for debugging).</summary>
        public int ActiveCount => _ghosts?.Count ?? 0;

        private void Awake()
        {
            _ghosts = new AfterimageActiveSet();
        }

        private void Update()
        {
            AfterimageFadeSettings fade = CurrentFade();
            _ghosts.Tick();

            if (autoCaptureInterval > 0f && fade.Now >= _nextCaptureTime)
            {
                _nextCaptureTime = fade.Now + autoCaptureInterval;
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
        }

        /// <summary>Capture the target's current pose and start its fade.</summary>
        [ContextMenu("Capture Now")]
        public void CaptureNow()
        {
            if (_ghosts == null || _ghosts.Count >= maxActive)
            {
                return;
            }

            AfterimageInstance ghost = AfterimageInstance.Create("Afterimage (probe)");
            var options = new CaptureOptions(bakeScaleIntoVertices, recalculateBounds: false, allowDisabledRenderer: false);
            CaptureStatus status = ghost.CaptureFrom(target, overrideMaterial, options);

            if (status != CaptureStatus.Success && logFailures)
            {
                Debug.LogWarning($"[Afterimage FX probe] Capture failed: {status}", this);
            }

            if (status == CaptureStatus.Success)
            {
                ghost.Begin(CurrentFade());
            }

            _ghosts.Add(ghost); // ghosts that did not start are released (destroyed) immediately
        }

        /// <summary>Destroy every ghost this probe owns.</summary>
        [ContextMenu("Release All")]
        public void ReleaseAll()
        {
            _ghosts?.ReleaseAll();
        }

        private AfterimageFadeSettings CurrentFade()
        {
            return new AfterimageFadeSettings(duration, startOpacity, endOpacity, color, fadeCurve, useUnscaledTime);
        }
    }
}
