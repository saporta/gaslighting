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
        bool _hasOverride;
        Vector3 _overrideFocus;
        float _overrideSmoothTime = -1f;
        float _overrideSmoothUntil;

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

            if (!target && !_hasOverride) return;
            transform.rotation = Rotation;
            float smooth = Time.time < _overrideSmoothUntil ? _overrideSmoothTime : followSmoothTime;
            transform.position = Vector3.SmoothDamp(transform.position, DesiredPosition(), ref _velocity, smooth);
        }

        /// <summary>The point the camera is looking at right now (player, or the cutscene focus).</summary>
        public Vector3 CurrentFocus => transform.position + Rotation * Vector3.forward * distance;

        Vector3 Focus => _hasOverride || !target ? _overrideFocus : target.position + targetOffset;

        Vector3 DesiredPosition() => Focus - Rotation * Vector3.forward * distance;

        /// <summary>Look at a fixed point instead of the player (e.g. a cutscene), moving there over ~<paramref name="moveTime"/> s.</summary>
        public void SetFocusOverride(Vector3 worldPoint, float moveTime = 0.6f)
        {
            _hasOverride = true;
            _overrideFocus = worldPoint;
            BeginSlowMove(moveTime);
        }

        /// <summary>Go back to following the player.</summary>
        public void ClearFocusOverride(float moveTime = 0.6f)
        {
            if (!_hasOverride) return;
            _hasOverride = false;
            BeginSlowMove(moveTime);
        }

        void BeginSlowMove(float moveTime)
        {
            // SmoothDamp reaches the target in roughly 3-4x its smooth time.
            _overrideSmoothTime = Mathf.Max(0.01f, moveTime / 3.5f);
            _overrideSmoothUntil = Time.time + moveTime * 2f;
        }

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
