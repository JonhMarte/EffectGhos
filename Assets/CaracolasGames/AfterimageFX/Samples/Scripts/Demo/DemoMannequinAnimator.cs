using UnityEngine;

namespace CaracolasGames.AfterimageFX.Samples
{
    /// <summary>
    /// Demo-only procedural run cycle for the placeholder mannequin: swings legs and arms, bends knees and
    /// elbows, and bobs the hips according to the <see cref="DemoMover"/> speed. It moves bones of real
    /// SkinnedMeshRenderers, so Afterimage FX captures a changing pose exactly as with an Animator.
    /// </summary>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Samples/Demo Mannequin Animator")]
    public sealed class DemoMannequinAnimator : MonoBehaviour
    {
        [SerializeField] private DemoMover mover;
        [SerializeField] private Transform hips;
        [SerializeField] private Transform legL, legR, kneeL, kneeR;
        [SerializeField] private Transform armL, armR, elbowL, elbowR;

        [SerializeField, Tooltip("Strides per second per m/s of speed.")]
        private float cadence = 0.35f;

        [SerializeField, Tooltip("Maximum leg swing in degrees (reached at 7 m/s).")]
        private float swing = 40f;

        private Quaternion _legL0, _legR0, _armL0, _armR0, _kneeL0, _kneeR0, _elbowL0, _elbowR0;
        private float _hipsY;
        private float _phase;

        private void Awake()
        {
            _legL0 = legL.localRotation;
            _legR0 = legR.localRotation;
            _armL0 = armL.localRotation;
            _armR0 = armR.localRotation;
            _kneeL0 = kneeL.localRotation;
            _kneeR0 = kneeR.localRotation;
            _elbowL0 = elbowL.localRotation;
            _elbowR0 = elbowR.localRotation;
            _hipsY = hips.localPosition.y;
        }

        private void Update()
        {
            float speed = mover != null ? mover.Speed : 0f;
            float amount = Mathf.Clamp01(speed / 7f);
            _phase += (1.2f + speed * cadence) * Mathf.PI * 2f * Time.deltaTime;

            float s = Mathf.Sin(_phase);
            float a = swing * amount;

            // Positive X rotation swings these limbs forward (see the mannequin's rig: limbs hang along -Y).
            legL.localRotation = _legL0 * Quaternion.Euler(s * a, 0f, 0f);
            legR.localRotation = _legR0 * Quaternion.Euler(-s * a, 0f, 0f);
            kneeL.localRotation = _kneeL0 * Quaternion.Euler(-Mathf.Max(0f, -s) * a * 1.6f, 0f, 0f);
            kneeR.localRotation = _kneeR0 * Quaternion.Euler(-Mathf.Max(0f, s) * a * 1.6f, 0f, 0f);

            armL.localRotation = _armL0 * Quaternion.Euler(-s * a * 0.9f, 0f, 0f);
            armR.localRotation = _armR0 * Quaternion.Euler(s * a * 0.9f, 0f, 0f);
            elbowL.localRotation = _elbowL0 * Quaternion.Euler(15f + 45f * amount, 0f, 0f);
            elbowR.localRotation = _elbowR0 * Quaternion.Euler(15f + 45f * amount, 0f, 0f);

            Vector3 hp = hips.localPosition;
            hp.y = _hipsY + Mathf.Abs(Mathf.Sin(_phase)) * 0.06f * amount;
            hips.localPosition = hp;
        }
    }
}
