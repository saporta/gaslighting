using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Makes a 2D SpriteRenderer face the camera in the 3D world and flips it to face the walking direction.
    /// Put it on the sprite child of the character (pivot at the feet).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    [ExecuteAlways]
    public class BillboardSprite : MonoBehaviour
    {
        public enum Mode
        {
            [Tooltip("Flat to the screen: looks exactly like a 2D sprite.")]
            FaceCamera,
            [Tooltip("Stays upright and only turns around Y toward the camera.")]
            UprightYOnly
        }

        public Mode mode = Mode.FaceCamera;
        [Tooltip("Flip the sprite when the character walks left on screen. The source art should face right.")]
        public bool flipWithMovement = true;
        public bool castShadows = false;

        SpriteRenderer _sr;
        Vector3 _lastPos;

        void OnEnable()
        {
            _sr = GetComponent<SpriteRenderer>();
            _lastPos = transform.position;
            _sr.shadowCastingMode = castShadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            _sr.receiveShadows = false;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (!cam) return;
            Transform c = cam.transform;

            if (mode == Mode.FaceCamera)
                transform.rotation = c.rotation;
            else
            {
                Vector3 fwd = Vector3.ProjectOnPlane(c.forward, Vector3.up);
                if (fwd.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            }

            if (flipWithMovement && Application.isPlaying)
            {
                Vector3 delta = transform.position - _lastPos;
                float screenX = Vector3.Dot(delta, c.right);
                if (Mathf.Abs(screenX) > 0.0005f) _sr.flipX = screenX < 0f;
            }
            _lastPos = transform.position;
        }
    }
}
