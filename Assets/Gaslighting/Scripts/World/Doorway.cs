using System.Collections;
using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// A doorway that sends the player to another linked doorway. Drag another Doorway into "Linked Doorway";
    /// with "Bidirectional" on, the other door is linked back automatically.
    /// The root needs a trigger collider; the player arrives at the linked door's Exit Point.
    /// </summary>
    public class Doorway : MonoBehaviour
    {
        [Header("Link")]
        public Doorway linkedDoorway;
        [Tooltip("When linking this door to another one, also link that one back to this.")]
        public bool bidirectional = true;
        [Tooltip("Where a player arriving at THIS door is placed (and faces). Defaults to the door itself.")]
        public Transform exitPoint;

        [Header("Use")]
        [Tooltip("Off: walking into the doorway travels. On: press E while inside.")]
        public bool requireInteract = false;
        public string promptText = "[E] Enter";

        [Header("Transition")]
        public float fadeOutTime = 0.2f;
        public float fadeInTime = 0.3f;

        static float s_LastTravelTime = -10f;
        static float s_FadeAlpha;
        static Doorway s_Fader;
        static Texture2D s_Black;

        bool _playerInside;
        bool _travelling;

        void Reset()
        {
            var col = GetComponent<Collider>();
            if (!col)
            {
                var box = gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 1.2f, 0.2f);
                box.size = new Vector3(1.5f, 2.4f, 0.8f);
                col = box;
            }
            col.isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (!other.GetComponentInParent<IsometricPlayerController>()) return;
            _playerInside = true;
            if (!requireInteract) TryTravel();
        }

        void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<IsometricPlayerController>()) _playerInside = false;
        }

        void Update()
        {
            if (requireInteract && _playerInside && GameInput.InteractPressed()) TryTravel();
        }

        public void TryTravel()
        {
            var player = IsometricPlayerController.Instance;
            if (!player || !linkedDoorway || _travelling) return;
            if (Time.time - s_LastTravelTime < 0.5f) return;
            StartCoroutine(TravelRoutine(player));
        }

        IEnumerator TravelRoutine(IsometricPlayerController player)
        {
            _travelling = true;
            s_LastTravelTime = Time.time;
            s_Fader = this;
            player.InputEnabled = false;

            for (float t = 0; t < fadeOutTime; t += Time.deltaTime)
            {
                s_FadeAlpha = t / fadeOutTime;
                yield return null;
            }
            s_FadeAlpha = 1f;

            Transform dest = linkedDoorway.exitPoint ? linkedDoorway.exitPoint : linkedDoorway.transform;
            player.Teleport(dest.position, Quaternion.Euler(0f, dest.eulerAngles.y, 0f));
            _playerInside = false;

            var camFollow = FindFirstObjectByType<IsometricCameraFollow>();
            if (camFollow) camFollow.SnapToTarget();

            yield return null;

            for (float t = 0; t < fadeInTime; t += Time.deltaTime)
            {
                s_FadeAlpha = 1f - t / fadeInTime;
                yield return null;
            }
            s_FadeAlpha = 0f;

            player.InputEnabled = true;
            s_LastTravelTime = Time.time;
            _travelling = false;
        }

        void OnGUI()
        {
            if (s_Fader == this && s_FadeAlpha > 0f)
            {
                if (!s_Black) s_Black = Texture2D.blackTexture;
                var prev = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, s_FadeAlpha);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), s_Black);
                GUI.color = prev;
            }

            if (requireInteract && _playerInside && !_travelling && linkedDoorway)
                InteractionPrompt.Draw(transform.position + Vector3.up * 2.8f, promptText);
        }

        void OnValidate()
        {
            if (linkedDoorway == this) linkedDoorway = null;
            if (bidirectional && linkedDoorway && linkedDoorway.linkedDoorway != this)
            {
                linkedDoorway.linkedDoorway = this;
#if UNITY_EDITOR
                UnityEditor.EditorUtility.SetDirty(linkedDoorway);
#endif
            }
        }

        void OnDrawGizmos()
        {
            if (exitPoint)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(exitPoint.position + Vector3.up * 0.1f, 0.25f);
                Gizmos.DrawRay(exitPoint.position + Vector3.up * 0.1f, exitPoint.forward * 0.8f);
            }
            if (linkedDoorway)
            {
                Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.7f);
                Gizmos.DrawLine(transform.position + Vector3.up * 2f, linkedDoorway.transform.position + Vector3.up * 2f);
            }
        }
    }
}
