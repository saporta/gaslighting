using System.Collections.Generic;
using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Invisible rectangle that marks where the character is allowed to walk. Nothing is rendered in the game;
    /// in the Scene view it shows as a green area. Position, rotate (Y) and resize it with <see cref="size"/>.
    /// Overlap several to build any shape (streets, rooms, corridors, bridges).
    ///
    /// As soon as one WalkableSurface exists in the scene, the player can only move where a surface lies under
    /// them. With none in the scene, movement is unrestricted.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class WalkableSurface : MonoBehaviour
    {
        static readonly List<WalkableSurface> s_All = new();

        /// <summary>True when at least one active surface exists (movement is then restricted).</summary>
        public static bool AnyActive => s_All.Count > 0;

        /// <summary>Every active surface.</summary>
        public static IReadOnlyList<WalkableSurface> All => s_All;

        /// <summary>World-space XZ rectangle covered by this surface (axis-aligned bounds of the rotated area).</summary>
        public Rect WorldRectXZ()
        {
            float hx = size.x * 0.5f, hz = size.y * 0.5f;
            Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector3 c = transform.TransformPoint(new Vector3((i & 1) == 0 ? -hx : hx, 0f, (i & 2) == 0 ? -hz : hz));
                min = Vector2.Min(min, new Vector2(c.x, c.z));
                max = Vector2.Max(max, new Vector2(c.x, c.z));
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        [Tooltip("Width (X) and depth (Z) of the walkable area, in local units.")]
        public Vector2 size = new(4f, 4f);

        [Tooltip("How far above/below the surface the character's feet may be and still count as on it. " +
                 "Lets stacked floors (e.g. a bridge over a street) stay separate.")]
        [Min(0.05f)] public float heightTolerance = 1.5f;

        [Tooltip("Also add an invisible collider so the character can stand on it (bridges, ledges with no visible floor collider).")]
        public bool solid = false;

        [Tooltip("Scene view colour.")]
        public Color gizmoColor = new(0.2f, 1f, 0.4f, 0.18f);

        BoxCollider _solidCollider;

        void OnEnable()
        {
            if (!s_All.Contains(this)) s_All.Add(this);
            SyncCollider();
        }

        void OnDisable() => s_All.Remove(this);

        void OnValidate() => SyncCollider();

        void SyncCollider()
        {
            if (!solid)
            {
                if (_solidCollider) _solidCollider.enabled = false;
                return;
            }
            if (!_solidCollider) _solidCollider = GetComponent<BoxCollider>();
            if (!_solidCollider)
            {
#if UNITY_EDITOR
                // AddComponent isn't allowed inside OnValidate; defer it.
                if (!Application.isPlaying)
                {
                    UnityEditor.EditorApplication.delayCall += () => { if (this && solid && !GetComponent<BoxCollider>()) { _solidCollider = gameObject.AddComponent<BoxCollider>(); SyncCollider(); } };
                    return;
                }
#endif
                _solidCollider = gameObject.AddComponent<BoxCollider>();
            }
            _solidCollider.enabled = true;
            _solidCollider.isTrigger = false;
            _solidCollider.center = new Vector3(0f, -0.05f, 0f);
            _solidCollider.size = new Vector3(size.x, 0.1f, size.y);
        }

        /// <summary>Is this world position on this surface?</summary>
        public bool Contains(Vector3 worldPos)
        {
            Vector3 local = transform.InverseTransformPoint(worldPos);
            Vector3 s = transform.lossyScale;
            float hx = size.x * 0.5f, hz = size.y * 0.5f;
            float heightWorld = Mathf.Abs(local.y * s.y);
            return Mathf.Abs(local.x) <= hx && Mathf.Abs(local.z) <= hz && heightWorld <= heightTolerance;
        }

        /// <summary>Is this world position on any walkable surface?</summary>
        public static bool IsWalkable(Vector3 worldPos)
        {
            for (int i = 0; i < s_All.Count; i++)
                if (s_All[i].Contains(worldPos)) return true;
            return false;
        }

        void OnDrawGizmos() => DrawGizmo(false);
        void OnDrawGizmosSelected() => DrawGizmo(true);

        void DrawGizmo(bool selected)
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            var c = gizmoColor;
            Gizmos.color = selected ? new Color(c.r, c.g, c.b, Mathf.Min(1f, c.a * 2f)) : c;
            Gizmos.DrawCube(Vector3.zero, new Vector3(size.x, 0.01f, size.y));
            Gizmos.color = new Color(c.r, c.g, c.b, selected ? 1f : 0.6f);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(size.x, 0.01f, size.y));
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
