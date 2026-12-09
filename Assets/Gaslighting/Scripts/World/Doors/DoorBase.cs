using System.Collections;
using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Base class for every door. A door sends the player to its <see cref="linkedDoor"/> and places them at that
    /// door's arrival point. Needs a trigger collider on the same GameObject (added automatically).
    ///
    /// Locking: tick <see cref="locked"/> and set <see cref="requiredKeyId"/>. The door refuses the player until they
    /// carry that key (see <see cref="KeyPickup"/> / <see cref="KeyInventory"/>), then unlocks, swings open on its
    /// hinge and lets them through. Leave <see cref="requiredKeyId"/> empty for a door that only opens from code
    /// (<see cref="Unlock"/>).
    ///
    /// Derive from it to make special doors (doors that play a sound, one-way doors, ...). Override
    /// <see cref="CanEnter"/>, <see cref="OnDepart"/>, <see cref="OnArrive"/>, <see cref="OnRefused"/>, <see cref="OnUnlocked"/>.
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

        [Header("Lock")]
        [Tooltip("Locked doors refuse the player until they have the required key.")]
        public bool locked = false;
        [Tooltip("Id of the key that opens this door (matches KeyPickup.keyId). Empty = can only be unlocked from code.")]
        public string requiredKeyId = "";
        [Tooltip("Remove the key from the inventory when it is used on this door.")]
        public bool consumeKey = true;
        [Tooltip("Also unlock the linked door when this one is unlocked.")]
        public bool unlockLinkedDoor = true;
        public string lockedText = "Locked.";
        [Tooltip("Optional object shown only while locked (a padlock, a chain, ...).")]
        public GameObject lockVisual;

        [Header("Sound")]
        [Tooltip("Played when the door opens (empty = the game's default door sound).")]
        public AudioClip openClip;
        [Range(0f, 1f)] public float openVolume = 0.8f;

        [Header("Hinge (optional)")]
        [Tooltip("The door leaf rotates around this transform's Y axis when it opens. Leave empty for no animation.")]
        public Transform hinge;
        [Tooltip("Degrees the leaf swings open. Negative swings the other way.")]
        public float openAngle = -100f;
        public float openTime = 0.45f;
        [Tooltip("Seconds the door stays open after the player went through before it swings shut.")]
        public float closeDelay = 1.2f;

        [Header("Camera Zoom")]
        [Tooltip("Zoom the camera when the player comes out on the other side of this door.")]
        public CameraZoomChange cameraZoom = new();

        [Header("Transition")]
        public float fadeOutTime = 0.2f;
        public float fadeInTime = 0.3f;

        static float s_LastTravelTime = -10f;
        static float s_FadeAlpha;
        static DoorBase s_Fader;

        protected bool PlayerInside { get; private set; }
        protected bool Travelling { get; private set; }

        public Transform ArrivalPoint => arrivalPoint ? arrivalPoint : transform;
        public bool IsLocked => locked;

        Quaternion _hingeClosed;
        float _openAmount;          // 0 = closed, 1 = fully open
        Coroutine _hingeRoutine;
        string _message;
        float _messageUntil;

        /// <summary>Link two doors to each other.</summary>
        public static void Link(DoorBase a, DoorBase b)
        {
            if (!a || !b || a == b) return;
            a.linkedDoor = b;
            b.linkedDoor = a;
        }

        // ---------- Locking ----------

        /// <summary>Lock or unlock the door (also usable from UnityEvents / other scripts).</summary>
        public void SetLocked(bool value)
        {
            if (locked == value) return;
            locked = value;
            if (lockVisual) lockVisual.SetActive(locked);
            if (!locked) OnUnlocked();
        }

        public void Lock() => SetLocked(true);

        public void Unlock()
        {
            SetLocked(false);
            if (unlockLinkedDoor && linkedDoor && linkedDoor.locked) linkedDoor.SetLocked(false);
        }

        /// <summary>True if the player could open this door right now (unlocked, or holding the key).</summary>
        public bool PlayerHasKey => !string.IsNullOrEmpty(requiredKeyId) && KeyInventory.Has(requiredKeyId);

        /// <summary>Show a short message above the door (e.g. "Locked.").</summary>
        public void ShowMessage(string text, float seconds = 1.6f)
        {
            _message = text;
            _messageUntil = Time.time + seconds;
        }

        // ---------- Overridable hooks ----------

        /// <summary>Return false to refuse travel. The base version handles the lock.</summary>
        protected virtual bool CanEnter(IsometricPlayerController player) =>
            linkedDoor && linkedDoor.isActiveAndEnabled && (!locked || PlayerHasKey);

        /// <summary>Called on this door just before the screen fades out.</summary>
        protected virtual void OnDepart(IsometricPlayerController player) { }

        /// <summary>Called on the destination door right after the player is placed there.</summary>
        protected virtual void OnArrive(IsometricPlayerController player) { }

        /// <summary>Called when the player tries to enter but <see cref="CanEnter"/> said no.</summary>
        protected virtual void OnRefused(IsometricPlayerController player)
        {
            if (!locked) return;
            ShowMessage(lockedText);
            Rattle();
        }

        /// <summary>Called when the door gets unlocked.</summary>
        protected virtual void OnUnlocked() { }

        // ---------- Unity ----------

        protected virtual void Reset()
        {
            var box = GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1.2f, 0.5f);
            box.size = new Vector3(1.5f, 2.4f, 1.0f);
        }

        protected virtual void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            if (hinge) _hingeClosed = hinge.localRotation;
            if (lockVisual) lockVisual.SetActive(locked);
        }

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
            player.InputEnabled = false;

            // Use the key, then swing the door open before going through.
            if (locked)
            {
                string keyName = KeyInventory.DisplayName(requiredKeyId);
                if (consumeKey) KeyInventory.Remove(requiredKeyId);
                Unlock();
                ShowMessage($"Unlocked with the {keyName}.", 1.2f);
                yield return new WaitForSeconds(0.35f);
            }
            GameAudio.PlayAt(openClip ? openClip : GameAudio.DoorOpen, transform.position + Vector3.up, openVolume, 0.05f, 0.3f); // mostly flat: the camera jumps to the other side mid-sound
            if (hinge) yield return SwingTo(1f, openTime);

            s_Fader = this;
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
            cameraZoom.Apply(instant: true); // the screen is black: you come out the other side already zoomed
            if (cam) cam.SnapToTarget();
            dest.OnArrive(player);
            dest.ShowOpenThenClose();   // the door you come out of is seen swinging shut behind you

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

            if (hinge)
            {
                yield return new WaitForSeconds(closeDelay);
                yield return SwingTo(0f, openTime * 1.4f);
            }
        }

        // ---------- Hinge animation ----------

        void ShowOpenThenClose()
        {
            if (!hinge) return;
            _openAmount = 1f;
            ApplyHinge();
            RunHinge(CloseAfter(closeDelay));
        }

        IEnumerator CloseAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            yield return SwingTo(0f, openTime * 1.4f);
        }

        void Rattle()
        {
            if (hinge) RunHinge(RattleRoutine());
        }

        void RunHinge(IEnumerator routine)
        {
            if (_hingeRoutine != null) StopCoroutine(_hingeRoutine);
            _hingeRoutine = StartCoroutine(routine);
        }

        IEnumerator RattleRoutine()
        {
            // A locked door jiggles a couple of degrees against its lock.
            const float duration = 0.35f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float a = Mathf.Sin(t * 70f) * (1f - t / duration) * 3f;
                hinge.localRotation = _hingeClosed * Quaternion.Euler(0f, a * Mathf.Sign(openAngle), 0f);
                yield return null;
            }
            ApplyHinge();
        }

        IEnumerator SwingTo(float target, float duration)
        {
            float start = _openAmount;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                // Opening: a heavy door that starts slow and swings; closing: eases in and lands with a small bounce.
                k = target > start ? k * k * (3f - 2f * k) : 1f - Mathf.Pow(1f - k, 3f);
                _openAmount = Mathf.Lerp(start, target, k);
                ApplyHinge();
                yield return null;
            }
            _openAmount = target;
            ApplyHinge();
        }

        void ApplyHinge()
        {
            if (hinge) hinge.localRotation = _hingeClosed * Quaternion.Euler(0f, openAngle * _openAmount, 0f);
        }

        // ---------- UI ----------

        protected virtual void OnGUI()
        {
            if (s_Fader == this && s_FadeAlpha > 0f)
            {
                var prev = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, s_FadeAlpha);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            if (Time.time < _messageUntil)
                InteractionPrompt.Draw(transform.position + Vector3.up * 3.1f, _message);
            else if (requireInteract && PlayerInside && !Travelling && linkedDoor)
                InteractionPrompt.Draw(transform.position + Vector3.up * 2.8f, promptText);
        }

        protected virtual void OnValidate()
        {
            if (linkedDoor == this) linkedDoor = null;
        }

        protected virtual void OnDrawGizmos()
        {
            Transform p = ArrivalPoint;
            Gizmos.color = locked ? new Color(1f, 0.45f, 0.2f) : Color.cyan;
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
