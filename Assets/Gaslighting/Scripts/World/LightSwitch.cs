using UnityEngine;
using UnityEngine.Events;

namespace Gaslighting
{
    /// <summary>
    /// A wall/post switch the player flips with E. Turns a <see cref="PosterFloodlight"/> (or anything hooked to
    /// the events) on and off. The lever child swings and the indicator glows while it's on.
    /// </summary>
    public class LightSwitch : MonoBehaviour
    {
        public PosterFloodlight target;
        public bool startOn = false;
        [Tooltip("Once on, it stays on.")]
        public bool oneWay = false;

        [Header("Interaction")]
        public float interactDistance = 1.5f;
        public float promptHeight = 1.7f;
        public string promptText = "[E] Flip the switch";

        [Header("Visual (optional)")]
        public Transform lever;
        public float leverAngle = 50f;
        public Renderer indicator;
        public Color indicatorOn = new(1f, 0.85f, 0.6f);

        [Header("Camera Zoom")]
        [Tooltip("Zoom the camera when the player switches it on.")]
        public CameraZoomChange cameraZoom = new();

        [Header("Sound")]
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.9f;

        public UnityEvent onSwitchedOn;
        public UnityEvent onSwitchedOff;

        public bool IsOn { get; private set; }

        AudioSource _audio;
        MaterialPropertyBlock _mpb;
        float _leverT;
        static readonly int ID_Emission = Shader.PropertyToID("_EmissionColor");

        void Start()
        {
            _audio = gameObject.AddComponent<AudioSource>();
            GameAudio.Setup3D(_audio, 1.5f, 20f);
            IsOn = startOn;
            _leverT = IsOn ? 1f : 0f;
            if (target) target.SetOn(IsOn, instant: true);
            UpdateVisual();
        }

        bool InRange()
        {
            var player = IsometricPlayerController.Instance;
            if (!player) return false;
            Vector3 d = player.transform.position - transform.position;
            if (Mathf.Abs(d.y) > 2f) return false;
            d.y = 0f;
            return d.magnitude <= interactDistance;
        }

        bool CanUse => !LampCutscene.Playing && !(oneWay && IsOn) && InRange();

        void Update()
        {
            if (CanUse && GameInput.InteractPressed()) Flip();

            float goal = IsOn ? 1f : 0f;
            if (!Mathf.Approximately(_leverT, goal))
            {
                _leverT = Mathf.MoveTowards(_leverT, goal, Time.deltaTime * 6f);
                UpdateVisual();
            }
        }

        public void Flip()
        {
            IsOn = !IsOn;
            var c = clip ? clip : GameAudio.LightSwitch;
            if (_audio && c) _audio.PlayOneShot(c, volume);
            if (target) target.SetOn(IsOn);
            if (IsOn) cameraZoom.Apply();
            (IsOn ? onSwitchedOn : onSwitchedOff)?.Invoke();
        }

        void UpdateVisual()
        {
            if (lever) lever.localRotation = Quaternion.Euler(Mathf.Lerp(-leverAngle, leverAngle, _leverT), 0f, 0f);
            if (indicator)
            {
                _mpb ??= new MaterialPropertyBlock();
                indicator.GetPropertyBlock(_mpb);
                _mpb.SetColor(ID_Emission, indicatorOn * (IsOn ? 2.5f : 0.05f));
                indicator.SetPropertyBlock(_mpb);
            }
        }

        void OnGUI()
        {
            if (CanUse) InteractionPrompt.Draw(transform.position + Vector3.up * promptHeight, promptText);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.4f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, interactDistance);
            if (target)
            {
                Gizmos.DrawLine(transform.position + Vector3.up, target.transform.position);
            }
        }
    }
}
