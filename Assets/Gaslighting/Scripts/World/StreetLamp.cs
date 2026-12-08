using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Gaslighting
{
    /// <summary>
    /// A static street lamp (radius Y) that can be toggled. Turning on behaves like an old gas/sodium lamp:
    /// it sputters and flickers, catches, then slowly warms up to full brightness and colour.
    /// The fog-clear radius follows the light's brightness, so darkness and fog are pushed back as it warms up
    /// and roll back in when it goes out.
    /// Call Toggle()/TurnOn()/TurnOff() from code or UnityEvents, or let the player press E nearby.
    /// </summary>
    [DisallowMultipleComponent]
    public class StreetLamp : MonoBehaviour
    {
        static readonly List<StreetLamp> s_All = new();
        static readonly int ID_EmissionColor = Shader.PropertyToID("_EmissionColor");

        [Header("State")]
        public bool startOn = true;

        [Header("Light (radius Y)")]
        [Tooltip("Radius of the lit area on the ground and of the fog it clears.")]
        [Min(0.1f)] public float lightRadius = 200f;
        [Tooltip("Brightness of the lit circle on the ground (roughly even across the whole circle).")]
        public float intensity = 10f;
        public Color lightColor = new(1f, 0.72f, 0.42f);
        [Tooltip("0 = hard circle edge, 0.5 = soft fade over half the radius.")]
        [Range(0f, 0.5f)] public float edgeSoftness = 0.06f;
        [Tooltip("Light height as a multiple of the radius. Higher = flatter, more even disc; lower = lights walls more.")]
        [Range(0.3f, 3f)] public float lightHeightFactor = 1.2f;
        [Range(0.5f, 1.5f)] public float fogClearMultiplier = 2f;

        [Header("Bulb")]
        public Color bulbEmissionColor = new(1f, 0.7f, 0.4f);
        public float bulbEmissionIntensity = 8f;

        [Header("Old-light turn on")]
        [Tooltip("Seconds of sputtering before the lamp catches.")]
        public float flickerDuration = 1.4f;
        [Tooltip("Seconds to warm up from dim/orange to full brightness.")]
        public float warmUpDuration = 1.8f;
        [Range(0f, 1f)] public float warmUpStartBrightness = 0.3f;
        public Color warmUpColor = new(1f, 0.4f, 0.15f);

        [Header("Turn off")]
        public float turnOffDuration = 0.4f;

        [Header("Idle flicker while on")]
        public bool idleFlicker = true;
        [Range(0f, 1f)] public float idleFlickerChancePerSecond = 0.06f;

        [Header("Interaction")]
        public bool playerCanToggle = true;
        public float interactDistance = 2.5f;
        public string promptText = "[E] Toggle lamp";

        [Header("References")]
        public Light lampLight;
        public Renderer bulbRenderer;
        public FogRevealer fogRevealer;

        [Header("Optional audio")]
        public AudioSource audioSource;
        public AudioClip flickerClip;

        [Header("Events")]
        public UnityEvent onTurnedOn;
        public UnityEvent onTurnedOff;

        /// <summary>Raised when the player switches the lamp on with the interact key.</summary>
        public event System.Action<StreetLamp> PlayerSwitchedOn;

        /// <summary>Centre of the lit circle on the ground.</summary>
        public Vector3 LitAreaCenter => LightGroundCenter();

        public bool IsOn { get; private set; }
        public float Brightness => _brightness;

        float _brightness;
        Color _color;
        Coroutine _routine;
        MaterialPropertyBlock _mpb;
        float _seed;

        void Awake()
        {
            _seed = Random.value * 100f;
            IsOn = startOn;
            SetLevel(startOn ? 1f : 0f, startOn ? lightColor : warmUpColor);
        }

        void OnEnable() => s_All.Add(this);
        void OnDisable()
        {
            s_All.Remove(this);
            _routine = null;
        }

        void OnValidate()
        {
            if (!Application.isPlaying) SetLevel(startOn ? 1f : 0f, startOn ? lightColor : warmUpColor);
        }

        // ---------- Public API ----------

        public void Toggle() => SetOn(!IsOn);
        public void TurnOn() => SetOn(true);
        public void TurnOff() => SetOn(false);

        public void SetOn(bool on, bool instant = false)
        {
            if (on == IsOn && _routine == null) return;
            IsOn = on;
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;

            if (instant || !isActiveAndEnabled)
            {
                SetLevel(on ? 1f : 0f, on ? lightColor : warmUpColor);
                (on ? onTurnedOn : onTurnedOff)?.Invoke();
                return;
            }
            _routine = StartCoroutine(on ? TurnOnRoutine() : TurnOffRoutine());
        }

        // ---------- Behaviour ----------

        void Update()
        {
            if (playerCanToggle && !LampCutscene.Playing && GameInput.InteractPressed() && IsClosestInRange())
            {
                Toggle();
                if (IsOn) PlayerSwitchedOn?.Invoke(this);
            }

            if (idleFlicker && IsOn && _routine == null && Random.value < idleFlickerChancePerSecond * Time.deltaTime)
                _routine = StartCoroutine(IdleFlickerRoutine());
        }

        IEnumerator TurnOnRoutine()
        {
            // 1) Sputter: the lamp tries to catch a few times. Gets more "on" the longer it tries.
            float t = 0f;
            while (t < flickerDuration)
            {
                float progress = t / flickerDuration;
                bool lit = Random.value < Mathf.Lerp(0.35f, 0.8f, progress);
                float hold;
                if (lit)
                {
                    float level = Random.Range(0.25f, 0.9f) * Mathf.Lerp(0.6f, 1f, progress);
                    SetLevel(level, Color.Lerp(warmUpColor, lightColor, Random.value * 0.4f));
                    PlayClick();
                    hold = Random.Range(0.03f, 0.12f);
                }
                else
                {
                    SetLevel(Random.Range(0f, 0.05f), warmUpColor);
                    hold = Random.Range(0.05f, 0.25f) * (1f - progress * 0.6f);
                }
                t += hold;
                yield return new WaitForSeconds(hold);
            }

            // 2) Catches, then warms up: dim orange -> full brightness and colour, with a fading shimmer.
            PlayClick();
            for (float w = 0f; w < warmUpDuration; w += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, w / warmUpDuration);
                float shimmer = 1f + (Mathf.PerlinNoise(Time.time * 25f, _seed) - 0.5f) * 0.3f * (1f - k);
                SetLevel(Mathf.Lerp(warmUpStartBrightness, 1f, k) * shimmer, Color.Lerp(warmUpColor, lightColor, k));
                yield return null;
            }

            SetLevel(1f, lightColor);
            _routine = null;
            onTurnedOn?.Invoke();
        }

        IEnumerator TurnOffRoutine()
        {
            float start = Mathf.Max(_brightness, 0.01f);
            Color startColor = _color;

            // Small surge, then it dies out and cools to orange.
            SetLevel(Mathf.Min(1.2f, start * 1.2f), startColor);
            PlayClick();
            yield return new WaitForSeconds(0.05f);

            for (float t = 0f; t < turnOffDuration; t += Time.deltaTime)
            {
                float k = t / turnOffDuration;
                SetLevel(start * (1f - k) * (1f - k), Color.Lerp(startColor, warmUpColor, k));
                yield return null;
            }

            SetLevel(0f, warmUpColor);
            _routine = null;
            onTurnedOff?.Invoke();
        }

        IEnumerator IdleFlickerRoutine()
        {
            int dips = Random.Range(1, 4);
            for (int i = 0; i < dips; i++)
            {
                SetLevel(Random.Range(0.15f, 0.6f), Color.Lerp(lightColor, warmUpColor, 0.4f));
                yield return new WaitForSeconds(Random.Range(0.03f, 0.08f));
                SetLevel(1f, lightColor);
                yield return new WaitForSeconds(Random.Range(0.04f, 0.15f));
            }
            _routine = null;
        }

        bool IsClosestInRange()
        {
            var player = IsometricPlayerController.Instance;
            if (!player) return false;
            Vector3 pp = player.transform.position;
            float myDist = FlatDistance(transform.position, pp);
            if (myDist > interactDistance) return false;

            foreach (var other in s_All)
            {
                if (other == this || !other.playerCanToggle) continue;
                float d = FlatDistance(other.transform.position, pp);
                if (d <= other.interactDistance && d < myDist) return false;
            }
            return true;
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f; b.y = 0f;
            return Vector3.Distance(a, b);
        }

        void PlayClick()
        {
            if (audioSource && flickerClip) audioSource.PlayOneShot(flickerClip, Random.Range(0.5f, 1f));
        }

        void SetLevel(float brightness, Color color)
        {
            _brightness = Mathf.Max(0f, brightness);
            _color = color;

            CircleLight.Apply(lampLight, LightGroundCenter(), lightRadius, intensity * _brightness, _color,
                edgeSoftness, lightHeightFactor);

            if (fogRevealer)
            {
                fogRevealer.radius = lightRadius * fogClearMultiplier;
                fogRevealer.strength = Mathf.Clamp01(_brightness);
                fogRevealer.edgeSoftness = edgeSoftness;
            }

            if (bulbRenderer)
            {
                _mpb ??= new MaterialPropertyBlock();
                bulbRenderer.GetPropertyBlock(_mpb);
                Color emission = bulbEmissionColor * _color * (bulbEmissionIntensity * _brightness);
                _mpb.SetColor(ID_EmissionColor, emission);
                bulbRenderer.SetPropertyBlock(_mpb);
            }
        }

        /// <summary>Ground point under the bulb (or under the lamp if there is no bulb).</summary>
        Vector3 LightGroundCenter()
        {
            Vector3 p = bulbRenderer ? bulbRenderer.transform.position : transform.position;
            p.y = transform.position.y;
            return p;
        }

        void OnGUI()
        {
            if (playerCanToggle && !LampCutscene.Playing && IsClosestInRange())
                InteractionPrompt.Draw(transform.position + Vector3.up * 2.2f, promptText);
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            UnityEditor.Handles.color = new Color(1f, 0.75f, 0.4f, 0.9f);
            UnityEditor.Handles.DrawWireDisc(LightGroundCenter() + Vector3.up * 0.05f, Vector3.up, lightRadius);
            UnityEditor.Handles.color = new Color(0.5f, 1f, 0.5f, 0.6f);
            UnityEditor.Handles.DrawWireDisc(transform.position + Vector3.up * 0.05f, Vector3.up, interactDistance);
        }
#endif
    }
}
