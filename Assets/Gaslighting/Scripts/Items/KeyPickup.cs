using System.Collections;
using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// A small key lying in the world. Walk into it (or press E next to it) to pick it up; it goes into
    /// <see cref="KeyInventory"/> and opens every locked door whose requiredKeyId matches <see cref="keyId"/>.
    /// The visual (any children) bobs and turns slowly so it catches the eye in the player's light.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class KeyPickup : MonoBehaviour
    {
        [Tooltip("Must match DoorBase.requiredKeyId on the door(s) it opens.")]
        public string keyId = "rusty_key";
        public string displayName = "Rusty Key";

        [Header("Pick up")]
        [Tooltip("Off: walking over it picks it up. On: press E while next to it.")]
        public bool requireInteract = false;
        public float pickupRadius = 0.9f;

        [Header("Sound")]
        [Tooltip("Played on pickup (empty = the game's default key pickup sound).")]
        public AudioClip pickupClip;
        [Range(0f, 1f)] public float pickupVolume = 0.8f;

        [Header("Idle animation")]
        [Tooltip("Child that bobs and spins. Defaults to the first child.")]
        public Transform visual;
        public float bobHeight = 0.08f;
        public float bobSpeed = 2.2f;
        public float spinSpeed = 70f;

        Vector3 _visualBase;
        bool _playerNear;
        bool _taken;

        void Reset()
        {
            var col = GetComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = pickupRadius;
            col.center = Vector3.up * 0.4f;
        }

        void Awake()
        {
            var col = GetComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = pickupRadius;
            if (!visual && transform.childCount > 0) visual = transform.GetChild(0);
            if (visual) _visualBase = visual.localPosition;
        }

        void Update()
        {
            if (visual && !_taken)
            {
                float phase = transform.position.x * 1.3f + transform.position.z;
                visual.localPosition = _visualBase + Vector3.up * (Mathf.Sin(Time.time * bobSpeed + phase) * bobHeight);
                visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
            }
            if (requireInteract && _playerNear && !_taken && GameInput.InteractPressed()) Take();
        }

        void OnTriggerEnter(Collider other)
        {
            if (!other.GetComponentInParent<IsometricPlayerController>()) return;
            _playerNear = true;
            if (!requireInteract) Take();
        }

        void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<IsometricPlayerController>()) _playerNear = false;
        }

        public void Take()
        {
            if (_taken) return;
            _taken = true;
            KeyInventory.Add(keyId, displayName);
            // Mostly flat so it's clearly heard; the key itself is switched off right after.
            GameAudio.PlayAt(pickupClip ? pickupClip : GameAudio.KeyPickup, transform.position, pickupVolume, 0f, 0.3f);
            GameHud.Toast($"Picked up the {displayName}.");
            StartCoroutine(PickupRoutine());
        }

        IEnumerator PickupRoutine()
        {
            // Quick "pop": rise, spin fast and shrink away.
            GetComponent<Collider>().enabled = false;
            Transform t = visual ? visual : transform;
            Vector3 startPos = t.localPosition, startScale = t.localScale;
            const float duration = 0.35f;
            for (float e = 0; e < duration; e += Time.deltaTime)
            {
                float k = e / duration;
                t.localPosition = startPos + Vector3.up * (k * 0.8f);
                t.localScale = startScale * (1f - k * k);
                t.Rotate(0f, 900f * Time.deltaTime, 0f, Space.World);
                yield return null;
            }
            gameObject.SetActive(false);
        }

        void OnGUI()
        {
            if (requireInteract && _playerNear && !_taken)
                InteractionPrompt.Draw(transform.position + Vector3.up * 1.2f, "[E] Pick up");
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.8f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.4f, pickupRadius);
        }
    }
}
