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

        private SpeedAfterimageTrigger _speedTrigger;

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponent<AfterimageController>();
            }

            _speedTrigger = GetComponent<SpeedAfterimageTrigger>();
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
                $"active {s.Active}/{controller.Profile.MaxActiveGhosts}  pooled {s.Inactive}  pieces {controller.LastCapturedPieceCount}  last {controller.LastSpawnResult}\n" +
                $"spawned {controller.SpawnCount}  created {s.Created}  recycled {s.Recycled}  discarded {s.Discarded}" +
                (_speedTrigger != null
                    ? $"\nspeed {_speedTrigger.CurrentSpeed:0.0} m/s ({_speedTrigger.Source})  {(_speedTrigger.IsActive ? "ON" : "off")}"
                    : string.Empty);
            GUI.Label(new Rect(screen.x - 130f, Screen.height - screen.y - 75f, 260f, 75f), text);
        }
    }
}
