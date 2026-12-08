using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Exposes Afterimage FX to Animation Events. Put it on the GameObject that has the Animator (or the
    /// legacy Animation component) and add events to your clips that call the methods below by name.
    /// It works with any Animator Controller: it does not read states, parameters or layers.
    /// </summary>
    /// <remarks>
    /// <para><b>Finding the controller:</b> if <c>Controller</c> is empty it uses the
    /// <see cref="AfterimageController"/> on this GameObject or on a parent (the Animator often sits on
    /// a child of the character root). Dash events use the <see cref="AfterimageDashTrigger"/> next to
    /// that controller, or the one assigned.</para>
    /// <para><b>Timing:</b> Animation Events fire while the Animator updates, possibly before the
    /// character's skinning for that frame is final. <see cref="SpawnFromAnimationEvent"/> therefore
    /// only records the request; the ghost is captured in this component's LateUpdate of the same frame.</para>
    /// <para><b>Missing events:</b> a transition can skip an event (for example the one ending a dash).
    /// The dash trigger's Max Dash Duration ends such dashes.</para>
    /// <para>Method names are prefixed with the action and end in "FromAnimationEvent" so they do not
    /// clash with methods of other components that also receive the events.</para>
    /// </remarks>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Afterimage Animation Event Bridge")]
    public sealed class AfterimageAnimationEventBridge : MonoBehaviour
    {
        [SerializeField, Tooltip("Controller to drive. Empty = the one on this GameObject or a parent.")]
        private AfterimageController controller;

        [SerializeField, Tooltip("Dash trigger for the dash events. Empty = the one next to the controller.")]
        private AfterimageDashTrigger dashTrigger;

        private bool _spawnRequested;
        private bool _warnedNoController;
        private bool _warnedNoDash;

        /// <summary>Controller receiving the events.</summary>
        public AfterimageController Controller
        {
            get
            {
                if (controller == null)
                {
                    controller = GetComponentInParent<AfterimageController>();
                }

                return controller;
            }
            set => controller = value;
        }

        /// <summary>Dash trigger receiving the dash events.</summary>
        public AfterimageDashTrigger DashTrigger
        {
            get
            {
                if (dashTrigger == null && Controller != null)
                {
                    dashTrigger = Controller.GetComponent<AfterimageDashTrigger>();
                }

                return dashTrigger;
            }
            set => dashTrigger = value;
        }

        /// <summary>True when a ghost was requested and will be captured in this frame's LateUpdate.</summary>
        public bool HasPendingSpawn => _spawnRequested;

        // ---- Animation Event targets ----------------------------------------------

        /// <summary>Animation Event: one ghost, captured at the end of this frame.</summary>
        public void SpawnFromAnimationEvent()
        {
            if (RequireController())
            {
                _spawnRequested = true;
            }
        }

        /// <summary>Animation Event: start a dash (until EndDashFromAnimationEvent or the safety limit).</summary>
        public void BeginDashFromAnimationEvent()
        {
            if (RequireDash())
            {
                DashTrigger.BeginDash();
            }
        }

        /// <summary>Animation Event: end the current dash.</summary>
        public void EndDashFromAnimationEvent()
        {
            if (RequireDash())
            {
                DashTrigger.EndDash();
            }
        }

        /// <summary>Animation Event (Float parameter): dash for that many seconds.</summary>
        public void DashFromAnimationEvent(float seconds)
        {
            if (RequireDash())
            {
                DashTrigger.Dash(seconds);
            }
        }

        /// <summary>Animation Event: start the controller's continuous trail.</summary>
        public void PlayFromAnimationEvent()
        {
            if (RequireController())
            {
                Controller.Play();
            }
        }

        /// <summary>Animation Event: stop the controller's continuous trail (controller's Stop Mode).</summary>
        public void StopFromAnimationEvent()
        {
            if (RequireController())
            {
                Controller.Stop();
            }
        }

        /// <summary>Animation Event (Float parameter): set the intensity of new ghosts (0..1).</summary>
        public void SetIntensityFromAnimationEvent(float intensity)
        {
            if (RequireController())
            {
                Controller.SetIntensity(intensity);
            }
        }

        /// <summary>
        /// Animation Event (Object parameter): switch to the given <see cref="AfterimageProfile"/>.
        /// Any other object type is ignored with a warning.
        /// </summary>
        public void SetProfileFromAnimationEvent(Object profile)
        {
            if (!RequireController())
            {
                return;
            }

            if (profile is AfterimageProfile p)
            {
                Controller.SetProfile(p);
            }
            else
            {
                Debug.LogWarning($"[Afterimage FX] '{name}': SetProfileFromAnimationEvent needs an AfterimageProfile, got '{(profile != null ? profile.GetType().Name : "null")}'.", this);
            }
        }

        // ---- internals -------------------------------------------------------------

        private void LateUpdate()
        {
            if (!_spawnRequested)
            {
                return;
            }

            _spawnRequested = false;
            if (Controller != null)
            {
                Controller.Spawn();
            }
        }

        private void OnDisable()
        {
            _spawnRequested = false;
        }

        private bool RequireController()
        {
            if (Controller != null)
            {
                return true;
            }

            if (!_warnedNoController)
            {
                _warnedNoController = true;
                Debug.LogWarning($"[Afterimage FX] '{name}': no AfterimageController found for the animation events.", this);
            }

            return false;
        }

        private bool RequireDash()
        {
            if (DashTrigger != null)
            {
                return true;
            }

            if (!_warnedNoDash)
            {
                _warnedNoDash = true;
                Debug.LogWarning($"[Afterimage FX] '{name}': dash animation event received but no AfterimageDashTrigger found.", this);
            }

            return false;
        }
    }
}
