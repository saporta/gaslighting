using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// The light the character carries. Keeps the point light and the fog revealer in sync with one radius (X).
    /// </summary>
    [DisallowMultipleComponent]
    public class CharacterLight : MonoBehaviour
    {
        [Header("Light (radius X)")]
        [Tooltip("Radius of the light and of the fog it clears around the character.")]
        [Min(0.1f)] public float lightRadius = 100f;
        [Tooltip("Brightness of the lit circle on the ground (roughly even across the whole circle).")]
        public float intensity = 10f;
        [Tooltip("0 = hard circle edge, 0.5 = soft fade over half the radius.")]
        [Range(0f, 0.5f)] public float edgeSoftness = 0.06f;
        [Tooltip("Light height as a multiple of the radius. Higher = flatter, more even disc; lower = lights walls more.")]
        [Range(0.3f, 3f)] public float lightHeightFactor = 1.2f;
        public Color lightColor = new(1f, 0.82f, 0.6f);
        [Tooltip("Scale of the fog-clear radius relative to the light radius.")]
        [Range(0.5f, 1.5f)] public float fogClearMultiplier = 1f;
        [Tooltip("Can be animated by gameplay (e.g. lantern running out of oil).")]
        [Range(0f, 1f)] public float brightness = 1f;

        [Header("Lantern flicker")]
        public bool lanternFlicker = true;
        [Range(0f, 0.5f)] public float flickerAmount = 0.1f;
        public float flickerSpeed = 6f;

        [Header("References")]
        public Light lightSource;
        public FogRevealer fogRevealer;

        float _seed;

        void Awake() => _seed = Random.value * 100f;

        void Update()
        {
            float flicker = 1f;
            if (lanternFlicker)
                flicker = 1f + (Mathf.PerlinNoise(Time.time * flickerSpeed, _seed) - 0.5f) * 2f * flickerAmount;
            Apply(brightness * flicker);
        }

        void OnValidate() => Apply(brightness);

        void Apply(float b)
        {
            CircleLight.Apply(lightSource, transform.position, lightRadius, intensity * b, lightColor,
                edgeSoftness, lightHeightFactor);

            if (fogRevealer)
            {
                fogRevealer.radius = lightRadius * fogClearMultiplier;
                fogRevealer.strength = Mathf.Clamp01(b);
                fogRevealer.edgeSoftness = edgeSoftness;
            }
        }
    }
}
