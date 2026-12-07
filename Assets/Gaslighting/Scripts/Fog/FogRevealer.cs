using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Clears the fog in a circle (on the XZ plane) around this transform.
    /// Usually driven by a light owner (CharacterLight / StreetLamp) that keeps radius and strength in sync with the light.
    /// </summary>
    [DisallowMultipleComponent]
    public class FogRevealer : MonoBehaviour
    {
        [Tooltip("World-space radius of the cleared area.")]
        [Min(0f)] public float radius = 5f;

        [Tooltip("0 = clears nothing, 1 = fully clears the fog inside the radius.")]
        [Range(0f, 1f)] public float strength = 1f;

        [Tooltip("Fraction of the radius used as a soft edge. 0 = hard circle.")]
        [Range(0f, 1f)] public float edgeSoftness = 0.06f;

        void OnEnable() => FogOfDarkness.Register(this);
        void OnDisable() => FogOfDarkness.Unregister(this);

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            UnityEditor.Handles.color = new Color(0.6f, 0.8f, 1f, 0.8f);
            var p = transform.position;
            UnityEditor.Handles.DrawWireDisc(new Vector3(p.x, 0.05f, p.z), Vector3.up, radius);
        }
#endif
    }
}
