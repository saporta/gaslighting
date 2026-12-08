using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Flipbook walk cycle for the billboard character: plays the walk frames while the character moves and
    /// shows the idle sprite when it stands still. Facing left/right is handled by <see cref="BillboardSprite"/>
    /// (the art faces down-right and is flipped for left).
    /// Put it on the Sprite child, next to the SpriteRenderer.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteWalkCycle : MonoBehaviour
    {
        public Sprite idle;
        [Tooltip("Walk frames in order (one loop).")]
        public Sprite[] walkFrames;
        [Tooltip("Frames per second at the reference speed (the art is timed at 8 fps = 1 s per loop).")]
        public float framesPerSecond = 8f;
        [Tooltip("Ground speed (m/s) the frame rate above is timed for. 0 = always play at the fixed rate.")]
        public float referenceSpeed = 4.5f;
        [Tooltip("Limits for the speed-matched frame rate (multiples of Frames Per Second).")]
        public Vector2 rateRange = new(0.6f, 1.4f);
        [Tooltip("Below this speed (m/s) the character counts as standing still.")]
        public float stopSpeed = 0.15f;
        [Tooltip("Keep walking this long after stopping, so short stops don't snap to idle (s).")]
        public float idleDelay = 0.08f;

        SpriteRenderer _sr;
        Vector3 _lastPos;
        float _phase, _speed, _stillTime;

        void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _lastPos = transform.position;
            if (idle) _sr.sprite = idle;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || !_sr) return;

            Vector3 delta = transform.position - _lastPos;
            _lastPos = transform.position;
            delta.y = 0f;
            float speed = delta.magnitude / dt;
            if (speed > 30f) speed = 0f;            // teleports (doors)
            _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-12f * dt));

            bool moving = _speed > stopSpeed;
            _stillTime = moving ? 0f : _stillTime + dt;

            if (walkFrames == null || walkFrames.Length == 0) return;
            if (moving || _stillTime < idleDelay)
            {
                float rate = framesPerSecond;
                if (referenceSpeed > 0f)
                    rate *= Mathf.Clamp(_speed / referenceSpeed, rateRange.x, rateRange.y);
                _phase = Mathf.Repeat(_phase + rate * dt, walkFrames.Length);
                var f = walkFrames[Mathf.Min((int)_phase, walkFrames.Length - 1)];
                if (f) _sr.sprite = f;
            }
            else
            {
                // Start the next walk on a contact pose rather than mid-stride.
                _phase = 0f;
                if (idle) _sr.sprite = idle;
            }
        }
    }
}
