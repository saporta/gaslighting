using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Visible cone of light in the air, from a lamp's bulb to its lit circle (straight down, or aimed for searchlights).
    /// Created at runtime by <see cref="StreetLamp"/>; brightness follows the lamp via <see cref="SetLevel"/>.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class LightShaft : MonoBehaviour
    {
        static readonly int ID_Color = Shader.PropertyToID("_Color");
        static readonly int ID_Fade = Shader.PropertyToID("_LengthFade");
        Vector4 _fade = new(0f, 0.2f, 0.25f, 0.85f);

        MeshRenderer _renderer;
        MaterialPropertyBlock _mpb;
        Vector3 _apex, _ground;
        float _radius = -1f;

        /// <summary>Rebuilds the cone if the shape changed (world space apex, ground centre, ground radius).</summary>
        public void SetShape(Vector3 apexWS, Vector3 groundCenterWS, float groundRadius, float apexRadius = 0.12f)
        {
            if ((apexWS - _apex).sqrMagnitude < 1e-4f && (groundCenterWS - _ground).sqrMagnitude < 1e-4f &&
                Mathf.Abs(groundRadius - _radius) < 1e-3f) return;
            _apex = apexWS; _ground = groundCenterWS; _radius = groundRadius;

            transform.SetPositionAndRotation(apexWS, Quaternion.identity);
            transform.localScale = Vector3.one;
            // Undo any parent scale so the mesh is in world units.
            var ls = transform.lossyScale;
            transform.localScale = new Vector3(1f / Mathf.Max(1e-4f, ls.x), 1f / Mathf.Max(1e-4f, ls.y), 1f / Mathf.Max(1e-4f, ls.z));

            GetComponent<MeshFilter>().sharedMesh = BuildCone(groundCenterWS - apexWS, groundRadius, apexRadius);
            _renderer = GetComponent<MeshRenderer>();
            _renderer.sharedMaterial = LightFx.ShaftMaterial;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        /// <summary>Where along the cone (0 = apex, 1 = end) it fades in (a..b) and out (c..d).</summary>
        public void SetFade(float inStart, float inEnd, float outStart, float outEnd) =>
            _fade = new Vector4(inStart, inEnd, outStart, outEnd);

        public void SetLevel(Color color, float strength)
        {
            if (!_renderer) return;
            _mpb ??= new MaterialPropertyBlock();
            _mpb.SetColor(ID_Color, color * Mathf.Max(0f, strength));
            _mpb.SetVector(ID_Fade, _fade);
            _renderer.SetPropertyBlock(_mpb);
            _renderer.enabled = strength > 0.001f;
        }

        static Mesh BuildCone(Vector3 toGround, float groundRadius, float apexRadius)
        {
            Vector3 axis = toGround.sqrMagnitude > 1e-6f ? toGround.normalized : Vector3.down;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            Vector3 w = Vector3.Cross(axis, u);
            const int seg = 40, rings = 6;
            var verts = new Vector3[(seg + 1) * (rings + 1)];
            var normals = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[seg * rings * 6];

            for (int j = 0; j <= rings; j++)
            {
                float v = j / (float)rings;
                float rad = Mathf.Lerp(apexRadius, groundRadius, v);
                Vector3 c = toGround * v;
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    var dir = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                    int k = j * (seg + 1) + i;
                    verts[k] = c + dir * rad;
                    // Normal of the slanted side.
                    float slope = (groundRadius - apexRadius) / Mathf.Max(0.01f, toGround.magnitude);
                    normals[k] = (dir - axis * slope).normalized;
                    uvs[k] = new Vector2(i / (float)seg, v);
                }
            }
            int t = 0;
            for (int j = 0; j < rings; j++)
            for (int i = 0; i < seg; i++)
            {
                int a = j * (seg + 1) + i, b = a + 1, c = a + seg + 1, d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
            var mesh = new Mesh { name = "LightShaftCone", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
