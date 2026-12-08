using System.Collections.Generic;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Samples
{
    /// <summary>
    /// Development probe for Phase 2: captures a SkinnedMeshRenderer pose and shows it as a
    /// static mesh so the capture can be checked by eye. It is NOT the ghost system (no fade,
    /// pooling or material override) and will be replaced by the real rendering in Phase 3.
    /// </summary>
    /// <remarks>
    /// Ownership: the probe creates one mesh and one GameObject per preview, owns both and
    /// destroys them in <see cref="Clear"/>, which also runs when the probe is disabled or destroyed.
    /// </remarks>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Diagnostics/Capture Preview Probe")]
    public sealed class CapturePreviewProbe : MonoBehaviour
    {
        [SerializeField, Tooltip("Renderer whose pose is captured.")]
        private SkinnedMeshRenderer target;

        [SerializeField, Tooltip("Bake the Transform scale into the vertices instead of applying it to the preview Transform.")]
        private bool bakeScaleIntoVertices = false;

        [SerializeField, Tooltip("Seconds between automatic captures in Play Mode. 0 = only manual captures.")]
        [Min(0f)]
        private float autoCaptureInterval = 0.5f;

        [SerializeField, Tooltip("Oldest previews are removed beyond this count.")]
        [Range(1, 20)]
        private int maxPreviews = 5;

        [SerializeField, Tooltip("Log every capture result to the Console.")]
        private bool logResults = true;

        private readonly List<Preview> _previews = new List<Preview>();
        private float _nextCaptureTime;

        private struct Preview
        {
            public GameObject Go;
            public Mesh Mesh;
        }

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

        /// <summary>Capture the target's current pose into a new preview.</summary>
        [ContextMenu("Capture Now")]
        public void CaptureNow()
        {
            Mesh mesh = AfterimageObjectUtility.CreateOwnedMesh("Capture Preview");
            var options = new CaptureOptions(bakeScaleIntoVertices, recalculateBounds: false, allowDisabledRenderer: false);
            CaptureStatus status = SkinnedPoseCapture.TryCapture(target, mesh, options, out CapturedPose pose);

            if (logResults)
            {
                Debug.Log($"[Afterimage FX probe] Capture of '{(target != null ? target.name : "null")}': {status}", this);
            }

            if (status != CaptureStatus.Success)
            {
                AfterimageObjectUtility.SafeDestroy(mesh);
                return;
            }

            var go = new GameObject($"Capture Preview {Time.frameCount}") { hideFlags = HideFlags.DontSave };
            go.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
            go.transform.localScale = pose.Scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            var meshRenderer = go.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterials = target.sharedMaterials; // shared, never instanced
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;

            _previews.Add(new Preview { Go = go, Mesh = mesh });
            while (_previews.Count > maxPreviews)
            {
                Release(_previews[0]);
                _previews.RemoveAt(0);
            }
        }

        /// <summary>Destroy every preview this probe created.</summary>
        [ContextMenu("Clear Previews")]
        public void Clear()
        {
            foreach (Preview p in _previews)
            {
                Release(p);
            }

            _previews.Clear();
        }

        private static void Release(Preview p)
        {
            AfterimageObjectUtility.SafeDestroy(p.Go);
            AfterimageObjectUtility.SafeDestroy(p.Mesh);
        }
    }
}
