using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// The light the character carries. Keeps the point light and the fog revealer in sync with one radius (X).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)] // after the player has moved and the sprite frame has changed: no lag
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

        public enum LightStyle
        {
            [Tooltip("A point light at hand height: long moving shadows, lights walls, brighter close to you.")]
            HandLantern,
            [Tooltip("The old even disc from high above.")]
            OverheadDisc,
        }

        [Header("Style")]
        public LightStyle style = LightStyle.HandLantern;
        [Tooltip("Lantern position relative to the character: x = screen right, y = up, z = toward the camera (m).")]
        public Vector3 lanternOffset = new(-0.38f, 0.9f, 0.25f);
        [Tooltip("Mirror the lantern's x offset when this sprite is flipped (the character turned around).")]
        public SpriteRenderer facingSprite;
        [Tooltip("Lock the light to the flashlight drawn in the sprite (follows every frame, no dangling). " +
                 "Falls back to Lantern Offset when there is no SpriteWalkCycle.")]
        public bool stickToSpriteFlashlight = true;
        [Tooltip("How far in front of the sprite (toward the camera) the light sits, so the sprite doesn't block it (m).")]
        public float flashlightForward = 0.15f;
        [Tooltip("Lantern brightness multiplier (it is brighter close by and falls off with distance).")]
        [Min(0f)] public float lanternPower = 3f;
        [Tooltip("Light range as a multiple of the radius.")]
        [Range(0.5f, 3f)] public float lanternRange = 1.4f;
        [Tooltip("Fake light bounced off the ground onto walls and undersides (0 = off).")]
        [Range(0f, 0.3f)] public float bounceStrength = 0.05f;
        [Tooltip("Halo around the lantern in the hazy air (0 = off).")]
        [Range(0f, 3f)] public float glowStrength = 1f;
        public float glowSize = 1.3f;

        [Header("Lantern flicker")]
        public bool lanternFlicker = true;
        [Range(0f, 0.5f)] public float flickerAmount = 0.15f;
        public float flickerSpeed = 6f;
        [Tooltip("How often (per second) the flame gutters: a quick dip in brightness.")]
        [Range(0f, 2f)] public float gutterChancePerSecond = 0.35f;
        [Tooltip("How far the light dips when it gutters (0.4 = down to 60%).")]
        [Range(0f, 1f)] public float gutterDepth = 0.4f;

        [Header("Sway (lantern swinging with movement)")]
        public bool sway = true;
        [Tooltip("How far (metres) the light circle lags behind per m/s of movement.")]
        [Range(0f, 0.3f)] public float swayAmount = 0.14f;
        [Tooltip("Upper limit of the offset, in metres.")]
        [Range(0f, 1.5f)] public float maxSway = 0.7f;
        [Tooltip("Swing frequency of the lantern (higher = snappier).")]
        [Range(0.5f, 8f)] public float swayFrequency = 2.2f;
        [Tooltip("0 = swings forever, 1 = no overshoot.")]
        [Range(0.05f, 1f)] public float swayDamping = 0.35f;

        [Header("Ceilings")]
        [Tooltip("Lower the light below ceilings/overhangs above the character, so it doesn't light the top of them " +
                 "(the light normally hangs radius x height factor above the character).")]
        public bool avoidCeilings = true;
        [Tooltip("Gap kept between the light and the underside of the ceiling (m).")]
        [Min(0f)] public float ceilingClearance = 0.35f;
        [Tooltip("The light never goes lower than this above the character (m).")]
        [Min(0.5f)] public float minLightHeight = 1.6f;
        [Tooltip("How fast the light moves to its new height (higher = snappier).")]
        [Min(0.1f)] public float heightChangeSpeed = 12f;
        public LayerMask ceilingLayers = ~0;

        [Header("References")]
        public Light lightSource;
        public FogRevealer fogRevealer;

        float _seed;
        Vector3 _lastPos;
        Vector3 _swayOffset, _swayVelocity;
        float _height = -1f;
        float _gutter = 1f, _gutterTarget = 1f, _gutterUntil;

        Light _bounce;
        LightGlow _glow;
        float _side = 1f;
        SpriteWalkCycle _walkCycle;

        void Awake()
        {
            _seed = Random.value * 100f;
            _lastPos = transform.position;
            if (bounceStrength > 0f) _bounce = LightFx.EnsureChild<Light>(transform, "BounceLight (runtime)");
            if (glowStrength > 0f) _glow = LightFx.EnsureChild<LightGlow>(transform, "LightGlow (runtime)");
            if (!facingSprite) facingSprite = GetComponentInChildren<SpriteRenderer>();
            _walkCycle = GetComponentInChildren<SpriteWalkCycle>();
        }

        void Update()
        {
            float flicker = 1f;
            if (lanternFlicker)
            {
                flicker = 1f + (Mathf.PerlinNoise(Time.time * flickerSpeed, _seed) - 0.5f) * 2f * flickerAmount;
                // Occasional gutter: a short, fast dip (sometimes a double dip), like a draught on the flame.
                if (Time.time >= _gutterUntil)
                {
                    _gutterTarget = 1f;
                    if (Random.value < gutterChancePerSecond * Time.deltaTime)
                    {
                        _gutterTarget = 1f - gutterDepth * Random.Range(0.4f, 1f);
                        _gutterUntil = Time.time + Random.Range(0.04f, 0.14f);
                    }
                }
                _gutter = Mathf.Lerp(_gutter, _gutterTarget, 1f - Mathf.Exp(-(_gutterTarget < _gutter ? 40f : 12f) * Time.deltaTime));
                flicker *= _gutter;
            }
            UpdateSway();
            UpdateHeight();
            Apply(brightness * flicker);
        }

        /// <summary>
        /// The light lags slightly behind the direction of travel and swings back when the character stops,
        /// like a lantern on a handle (damped spring towards an offset opposite the velocity).
        /// </summary>
        void UpdateSway()
        {
            float dt = Time.deltaTime;
            Vector3 pos = transform.position;
            Vector3 vel = dt > 1e-5f ? (pos - _lastPos) / dt : Vector3.zero;
            _lastPos = pos;
            vel.y = 0f;
            if (vel.sqrMagnitude > 400f) vel = Vector3.zero; // teleports (doors) shouldn't fling the lantern

            if (!sway || dt <= 0f)
            {
                _swayOffset = _swayVelocity = Vector3.zero;
                return;
            }

            Vector3 target = Vector3.ClampMagnitude(-vel * swayAmount, maxSway);
            float w = swayFrequency * 2f * Mathf.PI;
            // Semi-implicit spring-damper integration (stable at low frame rates).
            Vector3 accel = (target - _swayOffset) * (w * w) - _swayVelocity * (2f * swayDamping * w);
            _swayVelocity += accel * dt;
            _swayOffset += _swayVelocity * dt;
            _swayOffset = Vector3.ClampMagnitude(_swayOffset, maxSway * 1.5f);
        }

        float FreeHeight => Mathf.Max(0.5f, lightRadius * lightHeightFactor);

        /// <summary>Height of the light above the character: the normal height, or just under a ceiling.</summary>
        void UpdateHeight()
        {
            float target = FreeHeight;
            if (avoidCeilings)
            {
                float ceiling = CeilingAbove(transform.position, target + ceilingClearance);
                if (ceiling < float.MaxValue)
                    target = Mathf.Clamp(ceiling - ceilingClearance, Mathf.Min(minLightHeight, target), target);
            }
            if (_height < 0f) _height = target;
            // Drop fast (no glare flash when walking under), rise a little slower.
            float speed = target < _height ? heightChangeSpeed * 2f : heightChangeSpeed;
            _height = Mathf.Lerp(_height, target, 1f - Mathf.Exp(-speed * Time.deltaTime));
        }

        /// <summary>Distance from <paramref name="feet"/> up to the nearest ceiling, or float.MaxValue.</summary>
        float CeilingAbove(Vector3 feet, float maxDistance)
        {
            float best = float.MaxValue;
            // Solid geometry (starts above the head so the character's own collider is skipped).
            const float start = 1.0f;
            if (Physics.SphereCast(feet + Vector3.up * start, 0.2f, Vector3.up, out RaycastHit hit,
                    maxDistance - start, ceilingLayers, QueryTriggerInteraction.Ignore))
                best = hit.distance + start;

            // Upper floors marked with a WalkableSurface (their slab may have no collider).
            var p = new Vector2(feet.x, feet.z);
            foreach (var s in WalkableSurface.All)
            {
                if (!s) continue;
                float dy = s.transform.position.y - feet.y - 0.3f; // assume the floor slab is ~0.3 m thick
                if (dy < 1.5f || dy >= best) continue;
                if (s.WorldRectXZ().Contains(p)) best = dy;
            }
            return best;
        }

        void OnValidate() => Apply(brightness);

        void Apply(float b)
        {
            Vector3 center = transform.position + (Application.isPlaying ? _swayOffset : Vector3.zero);
            if (style == LightStyle.HandLantern)
                ApplyLantern(center, b);
            else
            {
                float heightFactor = Application.isPlaying && _height > 0f ? _height / Mathf.Max(0.1f, lightRadius) : lightHeightFactor;
                CircleLight.Apply(lightSource, center, lightRadius, intensity * b, lightColor,
                    edgeSoftness, heightFactor);
            }

            if (_bounce) LightFx.ApplyBounce(_bounce, center, lightRadius * 0.7f, intensity * b, lightColor, bounceStrength);

            if (fogRevealer)
            {
                fogRevealer.radius = lightRadius * fogClearMultiplier;
                fogRevealer.strength = Mathf.Clamp01(b);
                fogRevealer.edgeSoftness = edgeSoftness;
            }
        }

        /// <summary>World position of the lantern (hand height, beside the character, swaying).</summary>
        public Vector3 LanternPosition(Vector3 center)
        {
            if (stickToSpriteFlashlight && Application.isPlaying && _walkCycle && _walkCycle.TryGetLightAnchor(out var anchor))
            {
                var c = Camera.main;
                return anchor - (c ? c.transform.forward : Vector3.forward) * flashlightForward;
            }
            var cam = Camera.main;
            Vector3 right = cam ? cam.transform.right : Vector3.right;
            Vector3 toCam = cam ? -cam.transform.forward : Vector3.back;
            right.y = 0f; toCam.y = 0f;
            right.Normalize(); toCam.Normalize();
            // Swap hands smoothly when the character turns around.
            float side = facingSprite && facingSprite.flipX ? -1f : 1f;
            _side = Application.isPlaying ? Mathf.MoveTowards(_side, side, Time.deltaTime * 8f) : side;
            // The swing also lifts the lantern a little at the ends of its arc.
            float lift = Application.isPlaying ? _swayOffset.sqrMagnitude * 0.6f : 0f;
            return center + right * (lanternOffset.x * _side) + Vector3.up * (lanternOffset.y + lift) + toCam * lanternOffset.z;
        }

        void ApplyLantern(Vector3 center, float b)
        {
            if (!lightSource) return;
            Vector3 pos = LanternPosition(center);
            float h = Mathf.Max(0.3f, lanternOffset.y);
            lightSource.type = LightType.Point;
            lightSource.transform.SetPositionAndRotation(pos, Quaternion.identity);
            lightSource.range = lightRadius * lanternRange;
            // Inverse-square: the ground right below gets intensity * lanternPower, further away falls off.
            lightSource.intensity = Mathf.Max(0f, intensity * b) * lanternPower * h * h;
            lightSource.color = lightColor;
            lightSource.enabled = b > 0.0001f;
            if (Application.isPlaying)
            {
                lightSource.shadows = LightShadows.Soft;
                // Keeps the character's own sprite (right next to the lantern) out of its shadow map.
                lightSource.shadowNearPlane = 0.45f;
            }
            if (_glow) _glow.Set(pos, glowSize, lightColor, b * glowStrength);
        }
    }
}
