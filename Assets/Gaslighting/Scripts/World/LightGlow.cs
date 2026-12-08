using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Soft halo of light in the air around a light source (camera-facing, drawn by the LightGlow shader).
    /// Created at runtime by <see cref="CharacterLight"/> and <see cref="StreetLamp"/>.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class LightGlow : MonoBehaviour
    {
        static readonly int ID_Color = Shader.PropertyToID("_Color");
        static readonly int ID_Size = Shader.PropertyToID("_Size");
        static Mesh s_Quad;

        MeshRenderer _renderer;
        MaterialPropertyBlock _mpb;

        void Awake()
        {
            if (!s_Quad)
            {
                s_Quad = new Mesh { name = "GlowQuad", hideFlags = HideFlags.DontSave };
                s_Quad.SetVertices(new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) });
                s_Quad.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
                s_Quad.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
                // Big bounds: the quad is expanded in the vertex shader.
                s_Quad.bounds = new Bounds(Vector3.zero, Vector3.one * 8f);
            }
            GetComponent<MeshFilter>().sharedMesh = s_Quad;
            _renderer = GetComponent<MeshRenderer>();
            _renderer.sharedMaterial = LightFx.GlowMaterial;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        public void Set(Vector3 positionWS, float size, Color color, float strength)
        {
            transform.position = positionWS;
            if (!_renderer) return;
            _mpb ??= new MaterialPropertyBlock();
            _mpb.SetColor(ID_Color, color * Mathf.Max(0f, strength));
            _mpb.SetFloat(ID_Size, size);
            _renderer.SetPropertyBlock(_mpb);
            _renderer.enabled = strength > 0.001f;
        }
    }
}
