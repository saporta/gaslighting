using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Parent object holding two doors that lead to each other. Drop the DoorPair prefab into the scene, then move
    /// "Door A" and "Door B" (its children) wherever you want — e.g. a street door and the matching door inside a house.
    /// The two child doors are found and linked automatically.
    /// </summary>
    [DisallowMultipleComponent]
    public class DoorPair : MonoBehaviour
    {
        public DoorBase doorA;
        public DoorBase doorB;

        void Awake() => AutoLink();

        void OnValidate() => AutoLink();

        void OnTransformChildrenChanged() => AutoLink();

        /// <summary>Uses the first two DoorBase children if not assigned, then links them to each other.</summary>
        public void AutoLink()
        {
            if (!doorA || !doorB)
            {
                var doors = GetComponentsInChildren<DoorBase>(true);
                if (!doorA && doors.Length > 0) doorA = doors[0];
                if (!doorB) foreach (var d in doors) if (d != doorA) { doorB = d; break; }
            }
            if (!doorA || !doorB || doorA == doorB) return;
            if (doorA.linkedDoor == doorB && doorB.linkedDoor == doorA) return;

            DoorBase.Link(doorA, doorB);
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorUtility.SetDirty(doorA);
                UnityEditor.EditorUtility.SetDirty(doorB);
            }
#endif
        }

        void OnDrawGizmos()
        {
            if (!doorA || !doorB) return;
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.9f);
            Vector3 a = doorA.transform.position + Vector3.up * 2.2f;
            Vector3 b = doorB.transform.position + Vector3.up * 2.2f;
            Gizmos.DrawLine(a, b);
            Gizmos.DrawWireSphere(a, 0.15f);
            Gizmos.DrawWireSphere(b, 0.15f);
        }
    }
}
