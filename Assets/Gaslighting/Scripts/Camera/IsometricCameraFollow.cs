using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Put this on the camera rig (parent of the Camera). Keeps a fixed isometric angle and smoothly follows the target.
    /// </summary>
    [DisallowMultipleComponent]
    public class IsometricCameraFollow : MonoBehaviour
    {
        [Header("Target")]
        public Transform target;
        public Vector3 targetOffset = new(0f, 1f, 0f);

        [Header("Angle")]
        [Range(10f, 89f)] public float pitch = 35f;
        public float yaw = 45f;
        public float distance = 30f;

        [Header("Lens")]
        public Camera cam;
        public bool orthographic = true;
        public float orthographicSize = 9f;
        public float perspectiveFov = 20f;

        [Header("Follow")]
        public float followSmoothTime = 0.15f;

        [Header("Zoom (mouse wheel)")]
        public bool allowZoom = true;
        public float minSize = 5f;
        public float maxSize = 16f;
        public float zoomStep = 1f;
        public float zoomLerpSpeed = 8f;

        Vector3 _velocity;
        float _targetSize;

        Quaternion Rotation => Quaternion.Euler(pitch, yaw, 0f);

        void Awake()
        {
            if (!cam) cam = GetComponentInChildren<Camera>();
            _targetSize = orthographicSize;
            ApplyLens();
            SnapToTarget();
        }

        void LateUpdate()
        {
            if (allowZoom)
            {
                float z = GameInput.ZoomDelta();
                if (z != 0f) _targetSize = Mathf.Clamp(_targetSize + z * zoomStep, minSize, maxSize);
                orthographicSize = Mathf.Lerp(orthographicSize, _targetSize, 1f - Mathf.Exp(-zoomLerpSpeed * Time.deltaTime));
            }
            ApplyLens();

            if (!target) return;
            transform.rotation = Rotation;
            transform.position = Vector3.SmoothDamp(transform.position, DesiredPosition(), ref _velocity, followSmoothTime);
        }

        Vector3 DesiredPosition() => target.position + targetOffset - Rotation * Vector3.forward * distance;

        /// <summary>Jump straight to the target (e.g. after teleporting through a doorway).</summary>
        public void SnapToTarget()
        {
            transform.rotation = Rotation;
            if (target) transform.position = DesiredPosition();
            _velocity = Vector3.zero;
        }

        void ApplyLens()
        {
            if (!cam) return;
            cam.orthographic = orthographic;
            if (orthographic) cam.orthographicSize = orthographicSize;
            else cam.fieldOfView = perspectiveFov;
        }

        void OnValidate()
        {
            if (!cam) cam = GetComponentInChildren<Camera>();
            ApplyLens();
            if (!Application.isPlaying) SnapToTarget();
        }
    }
}
