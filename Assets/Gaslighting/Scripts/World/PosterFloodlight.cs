using System.Collections;
using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// A strip of floodlights over a (huge) poster. While off, the poster sinks into the dark; switched on, the
    /// tubes stutter to life and the poster is lit from above. Driven by a <see cref="LightSwitch"/>.
    /// Built by Tools > Gaslighting > Set Up bigposter Floodlight And Switch (open scene).
    /// </summary>
    public class PosterFloodlight : MonoBehaviour
    {
        public Poster poster;
        public Light[] lights;
        [Tooltip("Emissive tube(s) of the strip.")]
        public Renderer[] tubes;

        [Header("Look")]
        [Tooltip("Spot intensity when fully on (set by the setup tool from the distance to the poster).")]
        public float[] lightIntensity;
        public Color tubeColor = new(0.95f, 0.97f, 1f);
        public float tubeGlow = 4f;
        [Tooltip("The poster's own glow when dark / lit (its print catching the light).")]
        public float posterGlowOff = 0.015f;
        public float posterGlowOn = 0.75f;

        [Header("Switching on")]
        public float flickerDuration = 1.4f;
        public float rampTime = 0.6f;

        [Header("Sound")]
        public AudioClip buzz;
        [Range(0f, 1f)] public float buzzVolume = 0.18f;
        public float buzzDistance = 45f;

        public bool IsOn { get; private set; }
        /// <summary>0..1: how lit the poster currently is.</summary>
        public float Level => _level;

        float _level;
        Coroutine _routine;
        MaterialPropertyBlock _mpb;
        AudioSource _buzz;
        Color _posterEmission = Color.white;
        static readonly int ID_Emission = Shader.PropertyToID("_EmissionColor");

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            var pr = PosterRenderer;
            if (pr && pr.sharedMaterial && pr.sharedMaterial.HasProperty(ID_Emission))
            {
                Color e = pr.sharedMaterial.GetColor(ID_Emission);
                float m = Mathf.Max(e.r, Mathf.Max(e.g, e.b));
                _posterEmission = m > 0.001f ? e / m : Color.white;
            }
            if (lights != null)
                foreach (var l in lights) if (l) l.enabled = true;

            var clip = buzz ? buzz : GameAudio.LightBuzz;
            if (clip)
            {
                _buzz = gameObject.AddComponent<AudioSource>();
                GameAudio.Setup3D(_buzz, 4f, buzzDistance);
                _buzz.clip = clip;
                _buzz.loop = true;
                _buzz.volume = 0f;
                _buzz.pitch = 0.85f;
                _buzz.Play();
            }
            SetLevel(0f);
        }

        Renderer PosterRenderer => poster && poster.paper ? poster.paper.GetComponent<Renderer>() : null;

        public void SetOn(bool on, bool instant = false)
        {
            IsOn = on;
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
            if (instant || !isActiveAndEnabled) { SetLevel(on ? 1f : 0f); return; }
            _routine = StartCoroutine(on ? TurnOn() : TurnOff());
        }

        IEnumerator TurnOn()
        {
            // The tubes try to strike a few times before they catch.
            float t = 0f;
            while (t < flickerDuration)
            {
                float k = t / flickerDuration;
                bool lit = Random.value < Mathf.Lerp(0.3f, 0.75f, k);
                SetLevel(lit ? Random.Range(0.3f, 0.95f) * Mathf.Lerp(0.5f, 1f, k) : Random.Range(0f, 0.06f));
                float hold = lit ? Random.Range(0.03f, 0.12f) : Random.Range(0.05f, 0.22f);
                yield return new WaitForSeconds(hold);
                t += hold;
            }
            float from = _level;
            for (float e = 0f; e < rampTime; e += Time.deltaTime)
            {
                SetLevel(Mathf.Lerp(from, 1f, Mathf.SmoothStep(0f, 1f, e / rampTime)));
                yield return null;
            }
            SetLevel(1f);
            _routine = null;
        }

        IEnumerator TurnOff()
        {
            float from = _level;
            for (float e = 0f; e < 0.25f; e += Time.deltaTime)
            {
                SetLevel(Mathf.Lerp(from, 0f, e / 0.25f));
                yield return null;
            }
            SetLevel(0f);
            _routine = null;
        }

        void Update()
        {
            // A faint shiver in the light once it's on.
            if (_routine == null && IsOn) SetLevel(1f - Mathf.PerlinNoise(Time.time * 7f, 0.3f) * 0.06f);
        }

        void SetLevel(float level)
        {
            _level = level;
            if (lights != null)
                for (int i = 0; i < lights.Length; i++)
                {
                    if (!lights[i]) continue;
                    float full = lightIntensity != null && i < lightIntensity.Length ? lightIntensity[i] : lights[i].intensity;
                    lights[i].intensity = full * level;
                    lights[i].enabled = level > 0.001f;
                }

            if (tubes != null)
                foreach (var r in tubes)
                {
                    if (!r) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(ID_Emission, tubeColor * (tubeGlow * level + 0.02f));
                    r.SetPropertyBlock(_mpb);
                }

            var pr = PosterRenderer;
            if (pr)
            {
                pr.GetPropertyBlock(_mpb);
                _mpb.SetColor(ID_Emission, _posterEmission * Mathf.Lerp(posterGlowOff, posterGlowOn, level));
                pr.SetPropertyBlock(_mpb);
            }

            if (_buzz) _buzz.volume = buzzVolume * level;
        }
    }
}
