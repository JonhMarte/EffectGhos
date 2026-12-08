using UnityEngine;

namespace CaracolasGames.AfterimageFX.DevTools
{
    /// <summary>Development-only: reports the procedural test rig's speed to an External speed trigger.</summary>
    [AddComponentMenu("Afterimage FX Dev/Dev Rig Speed Reporter")]
    public sealed class DevRigSpeedReporter : MonoBehaviour
    {
        [SerializeField] private SpeedAfterimageTrigger trigger;
        [SerializeField] private ProceduralSkinnedTestRig rig;

        private void Awake()
        {
            if (trigger == null)
            {
                trigger = GetComponent<SpeedAfterimageTrigger>();
            }

            if (rig == null)
            {
                rig = GetComponent<ProceduralSkinnedTestRig>();
            }
        }

        private void Update()
        {
            if (trigger != null && rig != null)
            {
                trigger.SetSpeed(rig.CurrentSpeed);
            }
        }
    }
}
