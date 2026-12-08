using System.Collections.Generic;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Samples
{
    /// <summary>
    /// Development probe: periodically captures a SkinnedMeshRenderer into
    /// <see cref="AfterimageInstance"/> ghosts so capture and representation can be checked by eye.
    /// It has no fade, profile or pooling; those arrive in later phases with the real controller.
    /// </summary>
    /// <remarks>
    /// Ownership: the probe owns the instances it creates and destroys their GameObjects
    /// (which releases their meshes) when they exceed <see cref="maxPreviews"/> or the probe is disabled.
    /// </remarks>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Diagnostics/Capture Preview Probe")]
    public sealed class CapturePreviewProbe : MonoBehaviour
    {
        [SerializeField, Tooltip("Renderer whose pose is captured.")]
        private SkinnedMeshRenderer target;

        [SerializeField, Tooltip("Material for every submesh of the ghost. Empty = keep the character's materials.")]
        private Material overrideMaterial;

        [SerializeField, Tooltip("Bake the Transform scale into the vertices instead of applying it to the ghost Transform.")]
        private bool bakeScaleIntoVertices = false;

        [SerializeField, Tooltip("Seconds between automatic captures in Play Mode. 0 = only manual captures.")]
        [Min(0f)]
        private float autoCaptureInterval = 0.25f;

        [SerializeField, Tooltip("Oldest ghosts are destroyed beyond this count.")]
        [Range(1, 20)]
        private int maxPreviews = 6;

        [SerializeField, Tooltip("Log every failed capture to the Console.")]
        private bool logFailures = true;

        private readonly List<AfterimageInstance> _previews = new List<AfterimageInstance>();
        private float _nextCaptureTime;

        private void Update()
        {
            if (autoCaptureInterval <= 0f || Time.time < _nextCaptureTime)
            {
                return;
            }

            _nextCaptureTime = Time.time + autoCaptureInterval;
            CaptureNow();
        }

        private void OnDisable()
        {
            Clear();
        }

        /// <summary>Capture the target's current pose into a new ghost.</summary>
        [ContextMenu("Capture Now")]
        public void CaptureNow()
        {
            AfterimageInstance ghost = AfterimageInstance.Create($"Capture Preview {Time.frameCount}");
            var options = new CaptureOptions(bakeScaleIntoVertices, recalculateBounds: false, allowDisabledRenderer: false);
            CaptureStatus status = ghost.CaptureFrom(target, overrideMaterial, options);

            if (status != CaptureStatus.Success)
            {
                if (logFailures)
                {
                    Debug.LogWarning($"[Afterimage FX probe] Capture failed: {status}", this);
                }

                AfterimageObjectUtility.SafeDestroy(ghost.gameObject);
                return;
            }

            _previews.Add(ghost);
            while (_previews.Count > maxPreviews)
            {
                AfterimageObjectUtility.SafeDestroy(_previews[0] != null ? _previews[0].gameObject : null);
                _previews.RemoveAt(0);
            }
        }

        /// <summary>Destroy every ghost this probe created.</summary>
        [ContextMenu("Clear Previews")]
        public void Clear()
        {
            foreach (AfterimageInstance ghost in _previews)
            {
                if (ghost != null)
                {
                    AfterimageObjectUtility.SafeDestroy(ghost.gameObject);
                }
            }

            _previews.Clear();
        }
    }
}
