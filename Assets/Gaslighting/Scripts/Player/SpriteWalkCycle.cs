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
        [Tooltip("Breathing loop shown while standing still (empty = the single Idle sprite).")]
        public Sprite[] idleFrames;
        [Tooltip("Idle loop speed (the art is timed at 8 fps = 1 s per breath).")]
        public float idleFramesPerSecond = 8f;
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

        [Header("Flashlight anchor (pixels in the frame, from the top-left)")]
        [Tooltip("Where the flashlight lens is in the idle sprite.")]
        public Vector2 idleLightPixel = new(213f, 342f);
        [Tooltip("Where the flashlight lens is in each breathing idle frame (same order as Idle Frames).")]
        public Vector2[] idleLightPixels =
        {
            new(213f, 342f), new(213f, 341.5f), new(214f, 341f), new(215.5f, 340.5f),
            new(216.5f, 340f), new(216.5f, 340.5f), new(215.5f, 341f), new(214f, 342f),
        };
        [Tooltip("Where the flashlight lens is in each walk frame (same order as Walk Frames).")]
        public Vector2[] walkLightPixels =
        {
            new(203f, 338f), new(206f, 342f), new(212f, 342f), new(217f, 341f),
            new(220f, 344f), new(217f, 347f), new(211f, 343f), new(205f, 337f),
        };

        [Header("Footsteps")]
        [Tooltip("Step sound (empty = the game's default).")]
        public AudioClip footstep;
        [Range(0f, 1f)] public float footstepVolume = 0.225f;
        [Tooltip("Walk frames where a foot hits the ground (two per loop).")]
        public int[] footContactFrames = { 0, 4 };
        [Range(0f, 0.3f)] public float footstepPitchJitter = 0.08f;

        SpriteRenderer _sr;
        AudioSource _steps;
        int _frame = -1; // -1 = idle
        int _idleFrame = -1;
        float _idlePhase;
        Vector3 _lastPos;
        float _phase, _speed, _stillTime;

        void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _lastPos = transform.position;
            ShowIdle(0f);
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
                int frame = Mathf.Min((int)_phase, walkFrames.Length - 1);
                if (frame != _frame && System.Array.IndexOf(footContactFrames, frame) >= 0) PlayStep();
                _frame = frame;
                _idleFrame = -1;
                _idlePhase = 0f;
                var f = walkFrames[_frame];
                if (f) _sr.sprite = f;
            }
            else
            {
                // Start the next walk on a contact pose rather than mid-stride.
                _phase = 0f;
                _frame = -1;
                ShowIdle(dt);
            }
        }

        void ShowIdle(float dt)
        {
            if (idleFrames != null && idleFrames.Length > 0)
            {
                _idlePhase = Mathf.Repeat(_idlePhase + idleFramesPerSecond * dt, idleFrames.Length);
                _idleFrame = Mathf.Min((int)_idlePhase, idleFrames.Length - 1);
                var f = idleFrames[_idleFrame];
                if (f) { _sr.sprite = f; return; }
            }
            _idleFrame = -1;
            if (idle) _sr.sprite = idle;
        }
    
        void PlayStep()
        {
            var clip = footstep ? footstep : GameAudio.Footstep;
            if (!clip) return;
            if (!_steps)
            {
                _steps = gameObject.AddComponent<AudioSource>();
                GameAudio.Setup3D(_steps, 2f, 25f);
            }
            _steps.pitch = 1f + Random.Range(-footstepPitchJitter, footstepPitchJitter);
            _steps.PlayOneShot(clip, footstepVolume * Random.Range(0.8f, 1f));
        }

        /// <summary>World position of the flashlight lens in the sprite currently shown (follows the frame and flip).</summary>
        public bool TryGetLightAnchor(out Vector3 world)
        {
            world = default;
            if (!_sr) _sr = GetComponent<SpriteRenderer>();
            var sprite = _sr ? _sr.sprite : null;
            if (!sprite) return false;
            Vector2 px = _frame >= 0 && walkLightPixels != null && _frame < walkLightPixels.Length
                ? walkLightPixels[_frame]
                : _idleFrame >= 0 && idleLightPixels != null && _idleFrame < idleLightPixels.Length
                    ? idleLightPixels[_idleFrame] : idleLightPixel;
            Rect rect = sprite.rect;
            float ppu = sprite.pixelsPerUnit;
            // Pixel from the top-left -> offset from the sprite pivot (pivot is in pixels from the bottom-left).
            var local = new Vector3((px.x - sprite.pivot.x) / ppu, ((rect.height - px.y) - sprite.pivot.y) / ppu, 0f);
            if (_sr.flipX) local.x = -local.x;
            world = transform.TransformPoint(local);
            return true;
        }
    }
}
