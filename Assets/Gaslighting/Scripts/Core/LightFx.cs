using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Shared helpers for the "more interesting light" features: procedural lamp cookies (cage bars, grime),
    /// fake bounce lights, and creating the runtime child lights/volumes. Everything here is generated at
    /// runtime, so no assets or scene changes are needed.
    /// </summary>
    public static class LightFx
    {
        // ------------------------------------------------------------------ child objects

        public static T EnsureChild<T>(Transform parent, string name) where T : Component
        {
            var t = parent.Find(name);
            if (!t)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                t = go.transform;
            }
            var c = t.GetComponent<T>();
            return c ? c : t.gameObject.AddComponent<T>();
        }

        // ------------------------------------------------------------------ bounce light

        /// <summary>
        /// Fake light bounced off the lit ground: a wide, shadowless spot placed a little *below* the ground,
        /// pointing up. It can't light the ground itself (the ground faces away from it), only what the
        /// ground would bounce light onto: nearby walls, props, the undersides of overhangs.
        /// </summary>
        public static void ApplyBounce(Light light, Vector3 groundCenter, float radius, float brightness, Color color,
            float strength)
        {
            if (!light) return;
            radius = Mathf.Max(0.5f, radius);
            light.type = LightType.Spot;
            light.shadows = LightShadows.None;
            light.transform.SetPositionAndRotation(groundCenter + Vector3.down * 0.6f,
                Quaternion.LookRotation(Vector3.up, Vector3.forward));
            light.spotAngle = 160f;
            light.innerSpotAngle = 60f;
            light.range = radius * 1.5f;
            float r = radius * 0.5f;
            light.intensity = Mathf.Max(0f, brightness) * strength * r * r;
            // Bounced light picks up the (grey) ground: a little less saturated than the source.
            light.color = Color.Lerp(color, new Color(0.8f, 0.78f, 0.75f), 0.35f);
            light.enabled = light.intensity > 0.0001f;
        }

        // ------------------------------------------------------------------ cookies

        static Texture2D[] s_LampCookies;

        /// <summary>One of a few procedural street-lamp cookies: soft uneven pool, grime and dirty glass (no hard shapes).</summary>
        public static Texture2D LampCookie(int variant)
        {
            s_LampCookies ??= new Texture2D[4];
            variant = Mathf.Abs(variant) % s_LampCookies.Length;
            if (!s_LampCookies[variant]) s_LampCookies[variant] = MakeLampCookie(variant);
            return s_LampCookies[variant];
        }

        static Texture2D MakeLampCookie(int variant)
        {
            const int size = 256;
            var rnd = new System.Random(7919 * (variant + 1));
            int bars = new[] { 4, 6, 5, 8 }[variant];
            float barRot = (float)rnd.NextDouble() * Mathf.PI;
                        float bandR = Mathf.Lerp(0.45f, 0.65f, (float)rnd.NextDouble());
            float seed = (float)rnd.NextDouble() * 100f;
            // One "broken pane" sector that is brighter (clear glass) and one sooty sector.
            float clearA = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float sootA = clearA + Mathf.PI * Mathf.Lerp(0.6f, 1.4f, (float)rnd.NextDouble());

            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Atan2(v, u);

                // Pool edge (soft, slightly wobbly).
                float wobble = (Mathf.PerlinNoise(Mathf.Cos(a) * 2f + seed, Mathf.Sin(a) * 2f + seed) - 0.5f) * 0.08f;
                float val = 1f - Smooth(0.7f + wobble, 0.98f + wobble, r);

                // Soft unevenness instead of hard cage shadows: a few broad, blurry darker lobes.
                float lobes = 0.5f + 0.5f * Mathf.Sin(a * bars * 0.5f + barRot + Mathf.PerlinNoise(r * 2f + seed, seed) * 2f);
                val *= 1f - 0.18f * lobes * Smooth(0.15f, 0.7f, r);
                // A faint ring from the glass band, very soft.
                float ring = 1f - Smooth(0.0f, 0.18f, Mathf.Abs(r - bandR));
                val *= 1f - ring * 0.12f;

                // Uneven, dirty glass.
                float grime = Mathf.PerlinNoise(u * 3.1f + seed, v * 3.1f - seed) * 0.6f
                            + Mathf.PerlinNoise(u * 9.7f - seed, v * 9.7f + seed) * 0.4f;
                val *= Mathf.Lerp(0.72f, 1.05f, grime);
                val *= 1f + 0.25f * Mathf.Max(0f, Mathf.Cos(a - clearA)) * Smooth(0.1f, 0.4f, r);
                val *= 1f - 0.3f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a - sootA)), 3f);

                byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(val) * 255f);
                px[y * size + x] = new Color32(b, b, b, b);
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = $"LampCookie_{variant}",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(1e-5f, b - a));
            return t * t * (3f - 2f * t);
        }

        // ------------------------------------------------------------------ materials

        static Material s_ShaftMat, s_GlowMat;

        public static Material ShaftMaterial => s_ShaftMat ? s_ShaftMat : s_ShaftMat = Make("Gaslighting_LightShaft");
        public static Material GlowMaterial => s_GlowMat ? s_GlowMat : s_GlowMat = Make("Gaslighting_LightGlow");

        static Material Make(string shaderResource)
        {
            var shader = Resources.Load<Shader>(shaderResource);
            if (!shader)
            {
                Debug.LogWarning($"Gaslighting: shader Resources/{shaderResource} not found.");
                return null;
            }
            return new Material(shader) { hideFlags = HideFlags.DontSave, enableInstancing = true };
        }
    }
}
