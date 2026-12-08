using UnityEngine;

namespace Gaslighting
{
    /// <summary>Camera-relative movement for an isometric character, using a CharacterController.</summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class IsometricPlayerController : MonoBehaviour
    {
        public static IsometricPlayerController Instance { get; private set; }

        [Header("Movement")]
        public float moveSpeed = 4.5f;
        public float rotationSpeed = 720f;
        public float gravity = -25f;

        [Header("Walkable Surfaces")]
        [Tooltip("When the scene has WalkableSurface areas, keep the character inside them.")]
        public bool restrictToWalkableSurfaces = true;
        [Tooltip("How far from the edge of a walkable area the character's centre stops.")]
        [Min(0f)] public float edgeMargin = 0.25f;

        [Tooltip("Movement is relative to this camera. Defaults to Camera.main.")]
        public Transform cameraTransform;

        /// <summary>Turn off to freeze the player (cutscenes, door transitions...).</summary>
        public bool InputEnabled { get; set; } = true;

        CharacterController _cc;
        float _verticalVelocity;

        void Awake() => _cc = GetComponent<CharacterController>();

        void OnEnable() => Instance = this;

        void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (!cameraTransform && Camera.main) cameraTransform = Camera.main.transform;

            Vector2 input = InputEnabled ? GameInput.Move() : Vector2.zero;

            Vector3 forward = Vector3.forward, right = Vector3.right;
            if (cameraTransform)
            {
                forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
                right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
            }

            Vector3 move = Vector3.ClampMagnitude(right * input.x + forward * input.y, 1f);

            if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 step = ConstrainToWalkable(move * moveSpeed * Time.deltaTime);
            _cc.Move(step + Vector3.up * _verticalVelocity * Time.deltaTime);

            if (move.sqrMagnitude > 0.001f)
            {
                var targetRot = Quaternion.LookRotation(move, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
            }
        }

        /// <summary>
        /// Keeps the horizontal step on WalkableSurfaces. If the full step leaves them, tries sliding along the
        /// world X and Z axes. If the character is already off every surface, movement isn't blocked so they can't get stuck.
        /// </summary>
        Vector3 ConstrainToWalkable(Vector3 step)
        {
            if (!restrictToWalkableSurfaces || !WalkableSurface.AnyActive || step.sqrMagnitude < 1e-8f) return step;

            Vector3 pos = transform.position;
            if (!WalkableSurface.IsWalkable(pos)) return step;

            if (IsStepWalkable(pos, step)) return step;

            Vector3 sx = new(step.x, 0f, 0f), sz = new(0f, 0f, step.z);
            bool okX = IsStepWalkable(pos, sx), okZ = IsStepWalkable(pos, sz);
            if (okX && okZ) return Mathf.Abs(step.x) >= Mathf.Abs(step.z) ? sx : sz;
            if (okX) return sx;
            if (okZ) return sz;
            return Vector3.zero;
        }

        bool IsStepWalkable(Vector3 pos, Vector3 step)
        {
            if (step.sqrMagnitude < 1e-10f) return false;
            Vector3 target = pos + step;
            return WalkableSurface.IsWalkable(target + step.normalized * edgeMargin);
        }

        /// <summary>Move the character along with a moving platform (lifts). Collides normally.</summary>
        public void CarryBy(Vector3 delta)
        {
            if (delta.sqrMagnitude < 1e-12f) return;
            _cc.Move(delta);
            if (delta.y > 0f) _verticalVelocity = -2f; // don't build up fall speed while being lifted
        }

        /// <summary>Instantly move the character (used by doors).</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            _cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _cc.enabled = true;
            _verticalVelocity = 0f;
            Physics.SyncTransforms();
        }
    }
}
