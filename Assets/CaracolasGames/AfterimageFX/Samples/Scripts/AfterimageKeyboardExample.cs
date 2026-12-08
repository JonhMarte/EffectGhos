using UnityEngine;
#if ENABLE_INPUT_SYSTEM && AFTERIMAGE_FX_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CaracolasGames.AfterimageFX.Samples
{
    /// <summary>
    /// Example of driving <see cref="AfterimageController"/> from your own script. It knows nothing
    /// about how the character moves: it only calls the public API.
    /// </summary>
    /// <remarks>
    /// Controls: Space = one ghost, hold Left Shift = continuous trail, Up/Down = intensity,
    /// P = next profile, C = clear ghosts, D = timed dash (needs an AfterimageDashTrigger). Works with the Input System package or the legacy Input
    /// Manager, whichever the project has enabled.
    /// </remarks>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Samples/Keyboard Example")]
    public sealed class AfterimageKeyboardExample : MonoBehaviour
    {
        [SerializeField, Tooltip("Controller to drive. Empty = the one on this GameObject.")]
        private AfterimageController controller;

        [SerializeField, Tooltip("Profiles cycled with P. Optional.")]
        private AfterimageProfile[] profiles = new AfterimageProfile[0];

        [SerializeField, Range(0.05f, 0.5f), Tooltip("Intensity change per key press.")]
        private float intensityStep = 0.1f;

        [SerializeField, Tooltip("Dash trigger used by D. Empty = the one on this GameObject (optional).")]
        private AfterimageDashTrigger dashTrigger;

        [SerializeField, Min(0.05f), Tooltip("Seconds of each dash started with D.")]
        private float dashDuration = 0.35f;

        private int _profileIndex;

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponent<AfterimageController>();
            }

            if (dashTrigger == null)
            {
                dashTrigger = GetComponent<AfterimageDashTrigger>();
            }
        }

        private void Update()
        {
            if (controller == null)
            {
                return;
            }

            if (SpacePressed())
            {
                controller.Spawn(); // one ghost
            }

            // Continuous trail only while Shift is held.
            if (ShiftHeld() && !controller.IsPlaying)
            {
                controller.Play();
            }
            else if (!ShiftHeld() && controller.IsPlaying)
            {
                controller.Stop();
            }

            if (UpPressed())
            {
                controller.SetIntensity(controller.Intensity + intensityStep);
            }

            if (DownPressed())
            {
                controller.SetIntensity(controller.Intensity - intensityStep);
            }

            if (ProfilePressed() && profiles.Length > 0)
            {
                _profileIndex = (_profileIndex + 1) % profiles.Length;
                controller.SetProfile(profiles[_profileIndex]);
            }

            if (DashPressed() && dashTrigger != null)
            {
                dashTrigger.Dash(dashDuration);
            }

            if (ClearPressed())
            {
                controller.ClearGhosts();
            }
        }

#if ENABLE_INPUT_SYSTEM && AFTERIMAGE_FX_INPUT_SYSTEM
        private static bool SpacePressed() => Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
        private static bool ShiftHeld() => Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
        private static bool UpPressed() => Keyboard.current != null && Keyboard.current.upArrowKey.wasPressedThisFrame;
        private static bool DownPressed() => Keyboard.current != null && Keyboard.current.downArrowKey.wasPressedThisFrame;
        private static bool ProfilePressed() => Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame;
        private static bool ClearPressed() => Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame;
        private static bool DashPressed() => Keyboard.current != null && Keyboard.current.dKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        private static bool SpacePressed() => Input.GetKeyDown(KeyCode.Space);
        private static bool ShiftHeld() => Input.GetKey(KeyCode.LeftShift);
        private static bool UpPressed() => Input.GetKeyDown(KeyCode.UpArrow);
        private static bool DownPressed() => Input.GetKeyDown(KeyCode.DownArrow);
        private static bool ProfilePressed() => Input.GetKeyDown(KeyCode.P);
        private static bool ClearPressed() => Input.GetKeyDown(KeyCode.C);
        private static bool DashPressed() => Input.GetKeyDown(KeyCode.D);
#else
        private static bool SpacePressed() => false;
        private static bool ShiftHeld() => false;
        private static bool UpPressed() => false;
        private static bool DownPressed() => false;
        private static bool ProfilePressed() => false;
        private static bool ClearPressed() => false;
        private static bool DashPressed() => false;
#endif
    }
}
