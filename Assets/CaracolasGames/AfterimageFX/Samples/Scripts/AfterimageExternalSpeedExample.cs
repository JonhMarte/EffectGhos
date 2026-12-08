using UnityEngine;

namespace CaracolasGames.AfterimageFX.Samples
{
    /// <summary>
    /// Example of connecting your own movement code to <see cref="SpeedAfterimageTrigger"/>:
    /// every frame, report the speed your controller already knows with
    /// <see cref="SpeedAfterimageTrigger.SetSpeed"/>. Set the trigger's Source to External.
    /// </summary>
    /// <remarks>
    /// Here the speed comes from the placeholder <see cref="ProceduralSkinnedTestRig"/>. In a real
    /// project, replace <c>ReadSpeed()</c> with your own value, for example:
    /// <code>
    /// trigger.SetSpeed(myMover.CurrentSpeed);            // your own script
    /// trigger.SetVelocity(characterController.velocity);  // a CharacterController
    /// trigger.SetVelocity(body.linearVelocity);           // a Rigidbody
    /// trigger.SetSpeed(agent.velocity.magnitude);         // a NavMeshAgent
    /// </code>
    /// Afterimage FX itself never references those components; only your bridge script does.
    /// </remarks>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Samples/External Speed Example")]
    public sealed class AfterimageExternalSpeedExample : MonoBehaviour
    {
        [SerializeField, Tooltip("Trigger that receives the speed. Empty = the one on this GameObject.")]
        private SpeedAfterimageTrigger trigger;

        [SerializeField, Tooltip("Source of the speed in this sample.")]
        private ProceduralSkinnedTestRig movement;

        private void Awake()
        {
            if (trigger == null)
            {
                trigger = GetComponent<SpeedAfterimageTrigger>();
            }

            if (movement == null)
            {
                movement = GetComponent<ProceduralSkinnedTestRig>();
            }
        }

        private void Update()
        {
            if (trigger != null)
            {
                trigger.SetSpeed(ReadSpeed());
            }
        }

        private float ReadSpeed()
        {
            return movement != null ? movement.CurrentSpeed : 0f;
        }
    }
}
