using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// A platform that carries the player between two floors.
    ///
    /// Put it on the lift object and assign the <see cref="WalkableSurface"/> lying on top of it
    /// (<see cref="walkSurface"/>). Standing on that surface for <see cref="waitTime"/> seconds sends the lift to the
    /// other floor; the player, the lift and its walkable surface move together. To ride back, step off and on
    /// again. An empty lift comes to the player
    /// when they walk up to its shaft on the other floor.
    ///
    /// The upper floor is found automatically (the nearest WalkableSurface above, next to the lift), or set
    /// <see cref="autoDetectHeight"/> off and type <see cref="travelHeight"/>.
    /// </summary>
    [DefaultExecutionOrder(-50)] // move before the player so they're carried in the same frame
    [DisallowMultipleComponent]
    public class Lift : MonoBehaviour
    {
        [Tooltip("The walkable area on top of the lift. Standing on it = riding the lift.")]
        public WalkableSurface walkSurface;

        [Header("Travel")]
        [Tooltip("Find the floor above automatically from the WalkableSurfaces next to the lift.")]
        public bool autoDetectHeight = true;
        [Tooltip("How far up the lift goes (used when Auto Detect Height is off, or nothing was found).")]
        public float travelHeight = 4f;
        [Tooltip("Seconds the player has to stand on the lift before it moves.")]
        public float waitTime = 1f;
        [Tooltip("Metres per second (average).")]
        public float speed = 2f;
        [Tooltip("Freeze the player's movement while the lift is moving.")]
        public bool lockPlayerWhileMoving = true;

        [Header("Calling")]
        [Tooltip("An empty lift comes to the player when they stand next to it on the other floor.")]
        public bool comeWhenCalled = true;
        [Tooltip("How close (metres, horizontally) to the lift the player must stand to call it.")]
        public float callDistance = 1.5f;

        public bool IsMoving { get; private set; }
        public bool IsUp => _level == 1;

        Vector3 _bottomPos, _surfaceBottomPos;
        bool _surfaceIsChild;
        int _level;          // 0 = bottom, 1 = top
        float _offset;       // current height above the bottom position
        float _standTimer;
        float _target;
        bool _waitForExit;   // after a ride, the player must step off before the lift reacts to them again
        IsometricPlayerController _rider;

        void Start()
        {
            _bottomPos = transform.position;
            if (walkSurface)
            {
                _surfaceIsChild = walkSurface.transform.IsChildOf(transform);
                _surfaceBottomPos = walkSurface.transform.position;
                if (autoDetectHeight && TryFindFloorAbove(out float h)) travelHeight = h;
            }
            else
            {
                Debug.LogWarning($"Lift '{name}': no walkSurface assigned, the lift can't tell when the player is on it.", this);
            }
        }

        /// <summary>Height from the lift's surface up to the lowest walkable surface above it, next to the lift.</summary>
        public bool TryFindFloorAbove(out float height)
        {
            height = 0f;
            if (!walkSurface) return false;
            Rect mine = walkSurface.WorldRectXZ();
            // Expand a little: the upper floor usually starts right at the edge of the shaft.
            mine = Rect.MinMaxRect(mine.xMin - 1f, mine.yMin - 1f, mine.xMax + 1f, mine.yMax + 1f);
            float y0 = walkSurface.transform.position.y;
            float best = float.MaxValue;
            foreach (var s in WalkableSurface.All)
            {
                if (!s || s == walkSurface) continue;
                float dy = s.transform.position.y - y0;
                if (dy < 0.75f || dy >= best) continue;
                if (s.WorldRectXZ().Overlaps(mine)) best = dy;
            }
            if (best == float.MaxValue) return false;
            height = best;
            return true;
        }

        void Update()
        {
            var player = IsometricPlayerController.Instance;
            if (!walkSurface || !player) return;

            if (IsMoving)
            {
                Step(player);
                return;
            }

            bool onLift = walkSurface.Contains(player.transform.position);
            if (onLift && _waitForExit) return;
            _waitForExit = false;

            if (onLift)
            {
                _standTimer += Time.deltaTime;
                if (_standTimer >= waitTime) Go(1 - _level, player);
            }
            else
            {
                _standTimer = 0f;
                if (comeWhenCalled && IsCallingFromOtherFloor(player.transform.position)) Go(1 - _level, null);
            }
        }

        bool IsCallingFromOtherFloor(Vector3 p)
        {
            float otherY = walkSurface.transform.position.y + (_level == 0 ? travelHeight : -travelHeight);
            if (Mathf.Abs(p.y - otherY) > 1f) return false;
            Rect r = walkSurface.WorldRectXZ();
            float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax);
            float dz = Mathf.Max(r.yMin - p.z, 0f, p.z - r.yMax);
            return dx * dx + dz * dz <= callDistance * callDistance;
        }

        void Go(int level, IsometricPlayerController rider)
        {
            _level = level;
            _target = level == 1 ? travelHeight : 0f;
            _rider = rider;
            _standTimer = 0f;
            IsMoving = true;
            if (_rider && lockPlayerWhileMoving) _rider.InputEnabled = false;
            _travelStart = _offset;
            _travelT = 0f;
        }

        float _travelStart, _travelT;

        void Step(IsometricPlayerController player)
        {
            float distance = Mathf.Abs(_target - _travelStart);
            float duration = Mathf.Max(0.1f, distance / Mathf.Max(0.01f, speed));
            _travelT = Mathf.Min(1f, _travelT + Time.deltaTime / duration);
            float k = _travelT * _travelT * (3f - 2f * _travelT); // ease in and out
            float newOffset = Mathf.Lerp(_travelStart, _target, k);
            float dy = newOffset - _offset;

            // Going up: lift the player first (free space above), then the platform.
            // Going down: lower the platform first, then the player onto it.
            if (dy > 0f && _rider) _rider.CarryBy(Vector3.up * dy);
            SetOffset(newOffset);
            if (dy < 0f && _rider) _rider.CarryBy(Vector3.up * dy);

            if (_travelT >= 1f)
            {
                IsMoving = false;
                if (_rider && lockPlayerWhileMoving) _rider.InputEnabled = true;
                _waitForExit = _rider != null;
                _rider = null;
            }
        }

        void SetOffset(float offset)
        {
            _offset = offset;
            transform.position = _bottomPos + Vector3.up * offset;
            if (!_surfaceIsChild) walkSurface.transform.position = _surfaceBottomPos + Vector3.up * offset;
            Physics.SyncTransforms();
        }

        void OnDisable()
        {
            if (_rider && lockPlayerWhileMoving) _rider.InputEnabled = true;
        }

        void OnDrawGizmosSelected()
        {
            if (!walkSurface) return;
            float h = travelHeight;
            if (!Application.isPlaying && autoDetectHeight && TryFindFloorAbove(out float found)) h = found;
            Rect r = walkSurface.WorldRectXZ();
            float y = walkSurface.transform.position.y - (Application.isPlaying ? _offset : 0f);
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
            Vector3 c = new(r.center.x, y + h * 0.5f, r.center.y);
            Gizmos.DrawWireCube(c, new Vector3(r.width, h, r.height));
            Gizmos.DrawWireCube(new Vector3(r.center.x, y + h, r.center.y), new Vector3(r.width, 0.02f, r.height));
        }
    }
}
