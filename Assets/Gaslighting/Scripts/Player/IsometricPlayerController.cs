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

            _cc.Move((move * moveSpeed + Vector3.up * _verticalVelocity) * Time.deltaTime);

            if (move.sqrMagnitude > 0.001f)
            {
                var targetRot = Quaternion.LookRotation(move, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
            }
        }

        /// <summary>Instantly move the character (used by doorways).</summary>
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
