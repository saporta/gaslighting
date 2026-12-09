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

        [Header("Realistic light")]
        [Tooltip("Shine from the bulb itself (real shadows from the pole, props and walls, brighter under the lamp) " +
                 "instead of from high above (even disc).")]
        public bool lightFromBulb = true;
        [Tooltip("Pattern the light with a procedural cage/grime cookie (-1 = random per lamp, -2 = none).")]
        public int cookieVariant = -1;
        [Tooltip("Fake light bounced off the lit ground onto walls and undersides (0 = off).")]
        [Range(0f, 0.3f)] public float bounceStrength = 0.07f;
        [Tooltip("Visible cone of light in the hazy air (0 = off).")]
        [Range(0f, 3f)] public float shaftStrength = 1f;
        [Tooltip("Halo around the bulb (0 = off).")]
        [Range(0f, 3f)] public float glowStrength = 1f;
        public float glowSize = 1.6f;

        [Header("Placement")]
        [Tooltip("Find the floor under the bulb with a raycast (for lights mounted on walls). Off = the lamp's own " +
                 "position is the floor.")]
        public bool findGroundBelow = false;
        [Tooltip("Height of the interaction prompt above the lamp's position.")]
        public float promptHeight = 2.2f;

        [Header("Aimed beam (searchlight)")]
        [Tooltip("If set, the light is a beam from Beam Origin aimed at this point instead of shining straight down.")]
        public Transform aimTarget;
        [Tooltip("Where the beam starts (the lens). Defaults to the bulb.")]
        public Transform beamOrigin;
        [Tooltip("Radius of the lit spot where the beam lands (m).")]
        [Min(0.1f)] public float beamRadius = 3.5f;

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
        public string promptText = "[E] Activate lamp";

        [Header("References")]
        public Light lampLight;
        public Renderer bulbRenderer;
        public FogRevealer fogRevealer;

        [Header("Camera Zoom")]
        [Tooltip("Zoom the camera when the player switches this light on.")]
        public CameraZoomChange cameraZoom = new();

        [Header("Audio (empty clips use the game's default sounds)")]
        public AudioSource audioSource;
        [Tooltip("Clicks while the lamp sputters on.")]
        public AudioClip flickerClip;
        [Tooltip("Played when the player flips the switch.")]
        public AudioClip toggleClip;
        [Range(0f, 1f)] public float toggleVolume = 0.8f;
        [Tooltip("Looping electrical hum while the lamp is lit.")]
        public AudioClip buzzClip;
        [Range(0f, 1f)] public float buzzVolume = 0.12f;
        [Tooltip("Distance (m) at which the hum fades out completely.")]
        public float buzzDistance = 9f;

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

        Light _bounce;
        LightShaft _shaft;
        LightGlow _glow;

        void Awake()
        {
            _seed = Random.value * 100f;
            SetUpRealisticLight();
            SetUpAudio();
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
                var tc = toggleClip ? toggleClip : GameAudio.LightSwitch;
                if (audioSource && tc) audioSource.PlayOneShot(tc, toggleVolume);
                if (IsOn)
                {
                    cameraZoom.Apply();
                    PlayerSwitchedOn?.Invoke(this);
                }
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
            var clip = flickerClip ? flickerClip : GameAudio.LightSwitch;
            if (audioSource && clip) audioSource.PlayOneShot(clip, Random.Range(0.15f, 0.35f));
        }

        void SetUpRealisticLight()
        {
            if (!Application.isPlaying) return;
            if (lampLight)
            {
                lampLight.shadows = LightShadows.Soft;
                lampLight.shadowNearPlane = 0.1f;
                if (cookieVariant > -2)
                {
                    int v = cookieVariant >= 0 ? cookieVariant
                        : Mathf.Abs(Mathf.RoundToInt(transform.position.x * 13.1f + transform.position.z * 7.7f));
                    lampLight.cookie = LightFx.LampCookie(v);
                }
            }
            // The bulb must not shadow its own light.
            if (bulbRenderer && lightFromBulb) bulbRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (bounceStrength > 0f) _bounce = LightFx.EnsureChild<Light>(transform, "BounceLight (runtime)");
            if (shaftStrength > 0f) _shaft = LightFx.EnsureChild<LightShaft>(transform, "LightShaft (runtime)");
            if (glowStrength > 0f) _glow = LightFx.EnsureChild<LightGlow>(transform, "LightGlow (runtime)");
        }

        /// <summary>Light height above the ground: just under the bulb, or radius x height factor.</summary>
        float LightHeight()
        {
            if (lightFromBulb && bulbRenderer)
                return Mathf.Max(0.5f, bulbRenderer.bounds.min.y - 0.05f - GroundY());
            return Mathf.Max(0.5f, lightRadius * lightHeightFactor);
        }

        Vector3 BeamOrigin() => beamOrigin ? beamOrigin.position
            : bulbRenderer ? bulbRenderer.bounds.center : transform.position + Vector3.up * 2f;

        void SetBeam(float brightness, Color color)
        {
            Vector3 origin = BeamOrigin();
            Vector3 target = aimTarget.position;
            Vector3 dir = target - origin;
            float dist = Mathf.Max(0.5f, dir.magnitude);
            dir /= dist;

            if (lampLight)
            {
                // Start just in front of the lens so the housing doesn't shadow its own beam.
                lampLight.type = LightType.Spot;
                lampLight.transform.SetPositionAndRotation(origin + dir * 0.35f, Quaternion.LookRotation(dir));
                float outer = Mathf.Clamp(2f * Mathf.Atan(beamRadius / dist) * Mathf.Rad2Deg, 1f, 170f);
                lampLight.spotAngle = outer;
                lampLight.innerSpotAngle = outer * Mathf.Clamp01(1f - Mathf.Max(edgeSoftness, 0.25f));
                lampLight.range = dist * 1.6f;
                lampLight.intensity = Mathf.Max(0f, intensity * brightness) * dist * dist;
                lampLight.color = color;
                lampLight.enabled = brightness > 0.0001f;
            }
            if (_bounce) LightFx.ApplyBounce(_bounce, target, beamRadius, intensity * brightness, color, bounceStrength);
            if (_shaft)
            {
                _shaft.SetShape(origin, target, beamRadius, 0.45f);
                _shaft.SetFade(0.0f, 0.06f, 0.8f, 1.05f);
                _shaft.SetLevel(color, brightness * shaftStrength);
            }
            if (_glow) _glow.Set(origin + dir * 0.2f, glowSize, color, brightness * glowStrength);
        }

        void SetLevel(float brightness, Color color)
        {
            _brightness = Mathf.Max(0f, brightness);
            _color = color;

            if (aimTarget)
            {
                SetBeam(_brightness, _color);
                UpdateRevealerAndBulb();
                return;
            }

            Vector3 ground = LightGroundCenter();
            float h = LightHeight();
            CircleLight.Apply(lampLight, ground, lightRadius, intensity * _brightness, _color,
                edgeSoftness, h / Mathf.Max(0.1f, lightRadius));

            if (_bounce) LightFx.ApplyBounce(_bounce, ground, lightRadius, intensity * _brightness, _color, bounceStrength);
            if (_shaft)
            {
                _shaft.SetShape(ground + Vector3.up * h, ground, lightRadius * 0.6f, 0.25f);
                _shaft.SetLevel(_color, _brightness * shaftStrength);
            }
            if (_glow)
            {
                Vector3 bulb = bulbRenderer ? bulbRenderer.bounds.center : ground + Vector3.up * h;
                _glow.Set(bulb, glowSize, _color, _brightness * glowStrength);
            }

            UpdateRevealerAndBulb();
        }

        AudioSource _buzz;

        void SetUpAudio()
        {
            if (!Application.isPlaying) return;
            if (!audioSource) audioSource = gameObject.AddComponent<AudioSource>();
            GameAudio.Setup3D(audioSource, 1.5f, 20f);

            var clip = buzzClip ? buzzClip : GameAudio.LightBuzz;
            if (!clip || buzzVolume <= 0f) return;
            var go = new GameObject("Buzz (runtime)");
            go.transform.SetParent(transform, false);
            go.transform.position = bulbRenderer ? bulbRenderer.bounds.center : transform.position + Vector3.up * 2f;
            _buzz = go.AddComponent<AudioSource>();
            GameAudio.Setup3D(_buzz, 1f, buzzDistance);
            _buzz.clip = clip;
            _buzz.loop = true;
            _buzz.volume = 0f;
            // Each lamp starts at a different point in the loop and pitch so they don't hum in unison.
            _buzz.pitch = Random.Range(0.94f, 1.06f);
            _buzz.time = Random.Range(0f, Mathf.Max(0f, clip.length - 0.1f));
            _buzz.Play();
        }

        void UpdateRevealerAndBulb()
        {
            // The hum follows the light: louder when brighter, silent when off.
            if (_buzz) _buzz.volume = buzzVolume * Mathf.Clamp01(_brightness);

            if (fogRevealer)
            {
                fogRevealer.radius = (aimTarget ? beamRadius : lightRadius) * fogClearMultiplier;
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

        float _groundY = float.NaN;

        /// <summary>Floor height under the light.</summary>
        float GroundY()
        {
            if (!findGroundBelow) return transform.position.y;
            if (Application.isPlaying && !float.IsNaN(_groundY)) return _groundY;
            Vector3 from = bulbRenderer ? bulbRenderer.bounds.center : transform.position;
            // Highest surface below the bulb that isn't part of the lamp itself.
            float y = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.point.y > y) y = hit.point.y;
            }
            if (float.IsNegativeInfinity(y)) y = transform.position.y - 2.2f;
            if (Application.isPlaying) _groundY = y;
            return y;
        }

        /// <summary>Ground point under the bulb (or under the lamp if there is no bulb); the beam target for searchlights.</summary>
        Vector3 LightGroundCenter()
        {
            if (aimTarget) return aimTarget.position;
            Vector3 p = bulbRenderer ? bulbRenderer.transform.position : transform.position;
            p.y = GroundY();
            return p;
        }

        void OnGUI()
        {
            if (playerCanToggle && !LampCutscene.Playing && IsClosestInRange())
                InteractionPrompt.Draw(transform.position + Vector3.up * promptHeight, promptText);
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            UnityEditor.Handles.color = new Color(1f, 0.75f, 0.4f, 0.9f);
            UnityEditor.Handles.DrawWireDisc(LightGroundCenter() + Vector3.up * 0.05f, Vector3.up, aimTarget ? beamRadius : lightRadius);
            if (aimTarget) UnityEditor.Handles.DrawDottedLine(BeamOrigin(), aimTarget.position, 4f);
            UnityEditor.Handles.color = new Color(0.5f, 1f, 0.5f, 0.6f);
            UnityEditor.Handles.DrawWireDisc(transform.position + Vector3.up * 0.05f, Vector3.up, interactDistance);
        }
#endif
    }
}
