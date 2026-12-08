using System.Collections;
using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Base class for every door. A door sends the player to its <see cref="linkedDoor"/> and places them at that
    /// door's arrival point. Needs a trigger collider on the same GameObject (added automatically).
    ///
    /// Derive from it to make special doors (locked doors, doors that need an item, one-way doors, doors that play
    /// a sound...). Override <see cref="CanEnter"/>, <see cref="OnDepart"/> and <see cref="OnArrive"/>.
    /// Use <see cref="DoorPair"/> to keep two linked doors under one parent.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public abstract class DoorBase : MonoBehaviour
    {
        [Header("Link")]
        [Tooltip("Where this door leads. Set automatically when the door is part of a DoorPair.")]
        public DoorBase linkedDoor;
        [Tooltip("Where (and facing which way) a player arriving at THIS door is placed. Defaults to the door itself.")]
        public Transform arrivalPoint;

        [Header("Use")]
        [Tooltip("Off: walking into the door travels. On: press E while standing in it.")]
        public bool requireInteract = false;
        public string promptText = "[E] Enter";

        [Header("Transition")]
        public float fadeOutTime = 0.2f;
        public float fadeInTime = 0.3f;

        static float s_LastTravelTime = -10f;
        static float s_FadeAlpha;
        static DoorBase s_Fader;

        protected bool PlayerInside { get; private set; }
        protected bool Travelling { get; private set; }

        public Transform ArrivalPoint => arrivalPoint ? arrivalPoint : transform;

        /// <summary>Link two doors to each other.</summary>
        public static void Link(DoorBase a, DoorBase b)
        {
            if (!a || !b || a == b) return;
            a.linkedDoor = b;
            b.linkedDoor = a;
        }

        // ---------- Overridable hooks ----------

        /// <summary>Return false to refuse travel (locked, needs a key, ...).</summary>
        protected virtual bool CanEnter(IsometricPlayerController player) => linkedDoor && linkedDoor.isActiveAndEnabled;

        /// <summary>Called on this door just before the screen fades out.</summary>
        protected virtual void OnDepart(IsometricPlayerController player) { }

        /// <summary>Called on the destination door right after the player is placed there.</summary>
        protected virtual void OnArrive(IsometricPlayerController player) { }

        /// <summary>Called when the player tries to enter but <see cref="CanEnter"/> said no.</summary>
        protected virtual void OnRefused(IsometricPlayerController player) { }

        // ---------- Unity ----------

        protected virtual void Reset()
        {
            var box = GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1.2f, 0.5f);
            box.size = new Vector3(1.5f, 2.4f, 1.0f);
        }

        protected virtual void Awake() => GetComponent<BoxCollider>().isTrigger = true;

        protected virtual void OnTriggerEnter(Collider other)
        {
            if (!other.GetComponentInParent<IsometricPlayerController>()) return;
            PlayerInside = true;
            if (!requireInteract) TryTravel();
        }

        protected virtual void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<IsometricPlayerController>()) PlayerInside = false;
        }

        protected virtual void Update()
        {
            if (requireInteract && PlayerInside && GameInput.InteractPressed()) TryTravel();
        }

        // ---------- Travel ----------

        public void TryTravel()
        {
            var player = IsometricPlayerController.Instance;
            if (!player || Travelling || Time.time - s_LastTravelTime < 0.5f) return;
            if (!CanEnter(player))
            {
                OnRefused(player);
                return;
            }
            StartCoroutine(TravelRoutine(player));
        }

        IEnumerator TravelRoutine(IsometricPlayerController player)
        {
            Travelling = true;
            s_LastTravelTime = Time.time;
            s_Fader = this;
            player.InputEnabled = false;
            OnDepart(player);

            for (float t = 0; t < fadeOutTime; t += Time.deltaTime)
            {
                s_FadeAlpha = t / fadeOutTime;
                yield return null;
            }
            s_FadeAlpha = 1f;

            var dest = linkedDoor;
            Transform p = dest.ArrivalPoint;
            player.Teleport(p.position, Quaternion.Euler(0f, p.eulerAngles.y, 0f));
            PlayerInside = false;

            var cam = FindFirstObjectByType<IsometricCameraFollow>();
            if (cam) cam.SnapToTarget();
            dest.OnArrive(player);

            yield return null;

            for (float t = 0; t < fadeInTime; t += Time.deltaTime)
            {
                s_FadeAlpha = 1f - t / fadeInTime;
                yield return null;
            }
            s_FadeAlpha = 0f;

            player.InputEnabled = true;
            s_LastTravelTime = Time.time;
            Travelling = false;
        }

        protected virtual void OnGUI()
        {
            if (s_Fader == this && s_FadeAlpha > 0f)
            {
                var prev = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, s_FadeAlpha);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            if (requireInteract && PlayerInside && !Travelling && linkedDoor)
                InteractionPrompt.Draw(transform.position + Vector3.up * 2.8f, promptText);
        }

        protected virtual void OnValidate()
        {
            if (linkedDoor == this) linkedDoor = null;
        }

        protected virtual void OnDrawGizmos()
        {
            Transform p = ArrivalPoint;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(p.position + Vector3.up * 0.1f, 0.25f);
            Gizmos.DrawRay(p.position + Vector3.up * 0.1f, p.forward * 0.8f);
            if (linkedDoor)
            {
                Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.7f);
                Gizmos.DrawLine(transform.position + Vector3.up * 2f, linkedDoor.transform.position + Vector3.up * 2f);
            }
        }
    }
}
