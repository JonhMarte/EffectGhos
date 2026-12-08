using UnityEngine;

namespace CaracolasGames.AfterimageFX.Samples
{
    /// <summary>
    /// Shows an <see cref="AfterimageController"/>'s state and pool counters above the character in
    /// the Game view. Diagnostics only: OnGUI allocates strings every frame, so disable it when
    /// measuring garbage collection in the Profiler.
    /// </summary>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Diagnostics/Debug Overlay")]
    public sealed class AfterimageDebugOverlay : MonoBehaviour
    {
        [SerializeField, Tooltip("Controller to display. Empty = the one on this GameObject.")]
        private AfterimageController controller;

        [SerializeField, Tooltip("Height of the label above the controller's target, in metres.")]
        private float height = 2.6f;

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponent<AfterimageController>();
            }
        }

        private void OnGUI()
        {
            Camera cam = Camera.main;
            if (controller == null || cam == null)
            {
                return;
            }

            Transform anchor = controller.TargetRenderer != null ? controller.TargetRenderer.transform : controller.transform;
            Vector3 screen = cam.WorldToScreenPoint(anchor.position + Vector3.up * height);
            if (screen.z <= 0f)
            {
                return;
            }

            AfterimagePoolStats s = controller.Stats;
            string text =
                $"{controller.Profile.name}  {(controller.IsPlaying ? "PLAYING" : "stopped")}  x{controller.Intensity:0.0}\n" +
                $"active {s.Active}/{controller.Profile.MaxActiveGhosts}  pooled {s.Inactive}  last {controller.LastSpawnResult}\n" +
                $"created {s.Created}  recycled {s.Recycled}  discarded {s.Discarded}";
            GUI.Label(new Rect(screen.x - 130f, Screen.height - screen.y - 60f, 260f, 60f), text);
        }
    }
}
