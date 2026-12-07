using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Turns a Light into a crisp, evenly lit disc on the ground: a spot light placed above the centre, pointing
    /// straight down, with the cone sized to the radius and a tight inner/outer angle for a hard edge.
    /// The intensity cancels the inverse-square falloff, so "brightness" is roughly what the ground receives.
    /// </summary>
    public static class CircleLight
    {
        /// <param name="groundCenter">Centre of the disc, on the ground.</param>
        /// <param name="edgeSoftness">0 = razor edge, 0.5 = soft fade over half the radius.</param>
        /// <param name="heightFactor">Light height as a multiple of the radius. Higher = flatter disc,
        /// lower = more light on vertical walls.</param>
        public static void Apply(Light light, Vector3 groundCenter, float radius, float brightness, Color color,
            float edgeSoftness, float heightFactor)
        {
            if (!light) return;

            radius = Mathf.Max(0.1f, radius);
            float h = Mathf.Max(0.5f, radius * heightFactor);

            light.type = LightType.Spot;
            light.transform.SetPositionAndRotation(
                groundCenter + Vector3.up * h,
                Quaternion.LookRotation(Vector3.down, Vector3.forward));

            float outer = Mathf.Clamp(2f * Mathf.Atan(radius / h) * Mathf.Rad2Deg, 1f, 179f);
            light.spotAngle = outer;
            light.innerSpotAngle = Mathf.Clamp(outer * (1f - edgeSoftness), 0f, outer);

            // Keep the range cut-off well beyond the disc edge so it doesn't fade the light out early.
            light.range = Mathf.Sqrt(radius * radius + h * h) * 1.6f;
            light.intensity = Mathf.Max(0f, brightness) * h * h;
            light.color = color;
            light.enabled = brightness > 0.0001f;
        }
    }
}
