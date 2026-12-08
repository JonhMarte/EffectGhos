using UnityEngine;

namespace CaracolasGames.AfterimageFX.Samples
{
    /// <summary>
    /// Demo-only movement: runs back and forth along the X axis at <see cref="Speed"/> m/s and turns around
    /// at the ends. Stands in for your own character controller; Afterimage FX does not read it directly
    /// (the Speed Afterimage Trigger measures this Transform).
    /// </summary>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Samples/Demo Mover")]
    public sealed class DemoMover : MonoBehaviour
    {
        [SerializeField, Range(0f, 14f), Tooltip("Running speed in m/s.")]
        private float speed = 4f;

        [SerializeField, Tooltip("Lane limits along world X.")]
        private float minX = -7f;

        [SerializeField]
        private float maxX = 7f;

        private float _direction = 1f;

        /// <summary>Running speed in m/s (0..14).</summary>
        public float Speed
        {
            get => speed;
            set => speed = float.IsNaN(value) ? 0f : Mathf.Clamp(value, 0f, 14f);
        }

        private void Update()
        {
            Vector3 p = transform.position;
            p.x += _direction * speed * Time.deltaTime;

            if (p.x > maxX)
            {
                p.x = maxX;
                _direction = -1f;
            }
            else if (p.x < minX)
            {
                p.x = minX;
                _direction = 1f;
            }

            transform.SetPositionAndRotation(p, Quaternion.LookRotation(new Vector3(_direction, 0f, 0f), Vector3.up));
        }
    }
}
